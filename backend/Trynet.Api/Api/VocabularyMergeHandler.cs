using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed class VocabularyMergeHandler(
    TrynetDbContext db,
    DatabaseCompetenceVocabulary vocabulary,
    ICurrentUser currentUser)
{
    private static readonly IComparer<string> Swedish =
        Comparer<string>.Create((a, b) => CultureInfo.GetCultureInfo("sv-SE").CompareInfo.Compare(a, b));

    public async Task<IResult> PreviewAsync(Guid targetId, VocabularyMergeRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var plan = await BuildPlanAsync(targetId, request.SourceId, tracking: false, ct);
        return plan.Error ?? Results.Ok(plan.Preview);
    }

    public async Task<IResult> MergeAsync(Guid targetId, VocabularyMergeRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var plan = await BuildPlanAsync(targetId, request.SourceId, tracking: true, ct);
        if (plan.Error is not null)
        {
            return plan.Error;
        }

        if (!string.Equals(request.Fingerprint, plan.Preview!.Fingerprint, StringComparison.Ordinal))
        {
            return Results.Conflict(
                "Kompetenserna eller profilerna har ändrats sedan förhandsvisningen. Ingenting sparades. Välj Slå ihop igen.");
        }

        var target = plan.Target!;
        var now = DateTimeOffset.UtcNow;
        var isRelational = db.Database.IsRelational();
        await using var transaction = isRelational ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {

            var movedLinks = await VocabularyMerge.RemoveAndCollectMovedLinksAsync(db, [(plan.Source!, target.Id)], [], ct);
            await db.SaveChangesAsync(ct);

            foreach (var (name, normalizedName) in plan.SynonymsToAdd!)
            {
                db.VocabularySynonyms.Add(new VocabularySynonymEntity
                {
                    Id = Guid.NewGuid(),
                    TermId = target.Id,
                    Name = name,
                    NormalizedName = normalizedName,
                });
            }

            target.UpdatedBy = currentUser.UserId;
            target.UpdatedAt = now;
            db.AddRange(movedLinks);
            await db.SaveChangesAsync(ct);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct);
            }
        }
        catch (DbUpdateException)
        {

            db.ChangeTracker.Clear();
            return Results.Conflict(
                "Sammanslagningen kunde inte sparas, och ingenting ändrades. Kompetenslistan kan ha ändrats samtidigt. Ladda om listan och försök igen.");
        }

        await ReloadVocabularyAsync();
        return Results.NoContent();
    }

    public async Task<IResult> MoveSynonymHereAsync(Guid targetId, MoveVocabularySynonymRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var target = await db.VocabularyTerms.FirstOrDefaultAsync(t => t.Id == targetId, ct);
        var synonym = await db.VocabularySynonyms.FirstOrDefaultAsync(s => s.Id == request.SynonymId, ct);
        var from = synonym is null ? null : await db.VocabularyTerms.FirstOrDefaultAsync(t => t.Id == synonym.TermId, ct);
        if (target is null || synonym is null || from is null)
        {
            return Results.NotFound("Kompetensen eller synonymen finns inte längre. Ladda om listan.");
        }

        if (from.Id == target.Id)
        {
            return Results.BadRequest($"\"{synonym.Name}\" är redan synonym till \"{target.Name}\".");
        }

        if (from.CaseSensitive && !target.CaseSensitive)
        {
            return Results.BadRequest(
                $"\"{from.Name}\" är skiftlägeskänslig men \"{target.Name}\" är det inte. Synonymen \"{synonym.Name}\" skulle då " +
                "träffa annonser med andra versaler och gemener, så den flyttas inte.");
        }

        var now = DateTimeOffset.UtcNow;
        synonym.TermId = target.Id;
        foreach (var term in new[] { from, target })
        {
            term.UpdatedBy = currentUser.UserId;
            term.UpdatedAt = now;
        }

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadVocabularyAsync();
        return Results.NoContent();
    }

    public async Task<IResult> PromoteSynonymAsync(Guid termId, Guid synonymId, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var from = await db.VocabularyTerms.FirstOrDefaultAsync(t => t.Id == termId, ct);
        var synonym = from is null ? null
            : await db.VocabularySynonyms.FirstOrDefaultAsync(s => s.Id == synonymId && s.TermId == termId, ct);
        if (synonym is null)
        {
            return Results.NotFound("Synonymen finns inte längre kvar under den kompetensen. Ladda om listan.");
        }

        var conflict = await VocabularyNameRules.FindConflictAsync(db, synonym.NormalizedName, excludeTermId: null, ct, excludeSynonymId: synonym.Id);
        if (conflict is not null)
        {
            return Results.BadRequest(new AdminNameConflictDto(
                $"\"{conflict.ExistingName}\" finns redan i kompetenslistan.", conflict.TermId, conflict.SynonymId));
        }

        var term = VocabularyMerge.NewTermFromSynonym(synonym, from!, currentUser.UserId, DateTimeOffset.UtcNow);
        VocabularyMerge.Promote(db, term, synonym, from!);

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadVocabularyAsync();
        return Results.Ok(new VocabularyPromotedDto(term.Id, term.Name));
    }

    private sealed record MergePlan(
        IResult? Error,
        VocabularyTermEntity? Target = null,
        VocabularyTermEntity? Source = null,
        List<(string Name, string NormalizedName)>? SynonymsToAdd = null,
        VocabularyMergePreviewDto? Preview = null);

    private async Task<MergePlan> BuildPlanAsync(Guid targetId, Guid sourceId, bool tracking, CancellationToken ct)
    {
        if (targetId == sourceId)
        {
            return new MergePlan(Results.BadRequest("En kompetens kan inte slås ihop med sig själv."));
        }

        var query = db.VocabularyTerms.Include(t => t.Synonyms).Where(t => t.Id == targetId || t.Id == sourceId);
        var terms = await (tracking ? query : query.AsNoTracking()).ToListAsync(ct);
        var target = terms.FirstOrDefault(t => t.Id == targetId);
        var source = terms.FirstOrDefault(t => t.Id == sourceId);
        if (target is null || source is null)
        {
            return new MergePlan(Results.NotFound("Kompetensen finns inte längre. Ladda om listan."));
        }

        if (source.CaseSensitive && !target.CaseSensitive)
        {
            return new MergePlan(Results.BadRequest(
                $"\"{source.Name}\" är skiftlägeskänslig men \"{target.Name}\" är det inte. \"{source.Name}\" skulle då träffa " +
                "annonser med andra versaler och gemener, så kompetenserna slås inte ihop."));
        }

        var taken = new HashSet<string>(target.Synonyms.Select(s => s.NormalizedName).Append(target.NormalizedName), StringComparer.Ordinal);
        var toAdd = new List<(string Name, string NormalizedName)>();
        var lost = new List<string>();
        foreach (var (name, normalizedName) in source.Synonyms.Select(s => (s.Name, s.NormalizedName)).Prepend((source.Name, source.NormalizedName)))
        {
            if (taken.Add(normalizedName))
            {
                toAdd.Add((name, normalizedName));
            }
            else
            {
                lost.Add(name);
            }
        }

        var sourceCandidates = await db.Set<CandidateSkillEntity>().Where(s => s.TermId == sourceId).Select(s => s.CandidateId).ToListAsync(ct);
        var targetCandidates = (await db.Set<CandidateSkillEntity>().Where(s => s.TermId == targetId).Select(s => s.CandidateId).ToListAsync(ct))
            .ToHashSet();
        var withBoth = sourceCandidates.Count(targetCandidates.Contains);

        var preview = new VocabularyMergePreviewDto(
            source.Name,
            target.Name,
            sourceCandidates.Count - withBoth,
            withBoth,
            toAdd.Select(s => s.Name).OrderBy(n => n, Swedish).ToList(),
            lost.OrderBy(n => n, Swedish).ToList(),
            "");

        var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { preview, targetId, sourceId, target.CaseSensitive }));
        return new MergePlan(null, target, source, toAdd, preview with { Fingerprint = Convert.ToHexString(hash) });
    }

    private async Task<IResult?> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(
                "Ändringen kunde inte sparas. Kompetenslistan kan ha ändrats samtidigt. Ladda om listan och försök igen.");
        }
    }

    private Task ReloadVocabularyAsync() => vocabulary.ReloadAsync(CancellationToken.None);
}
