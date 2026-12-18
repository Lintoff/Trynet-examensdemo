using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed class VocabularyImportHandler(
    TrynetDbContext db,
    DatabaseCompetenceVocabulary vocabulary,
    ICurrentUser currentUser)
{
    private static readonly IComparer<string> Swedish =
        Comparer<string>.Create((a, b) => CultureInfo.GetCultureInfo("sv-SE").CompareInfo.Compare(a, b));

    public async Task<IResult> PreviewAsync(JsonElement file, CancellationToken ct)
    {
        var denied = SuperAdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var plan = await BuildPlanAsync(file, tracking: false, ct);
        return Results.Ok(ToPreview(plan));
    }

    public async Task<IResult> ApplyAsync(VocabularyImportApplyRequest request, CancellationToken ct)
    {
        var denied = SuperAdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var plan = await BuildPlanAsync(request.File, tracking: true, ct);
        var preview = ToPreview(plan);
        if (preview.Errors.Count > 0)
        {
            return Results.BadRequest(preview);
        }

        if (!string.Equals(request.Fingerprint, preview.Fingerprint, StringComparison.Ordinal))
        {
            return Results.Conflict(
                "Kompetenslistan har ändrats sedan förhandsvisningen. Ingenting sparades. Välj filen igen för en ny förhandsvisning.");
        }

        var removeIds = (request.RemoveTermIds ?? []).ToHashSet();
        var removals = plan.Missing.Where(m => removeIds.Contains(m.Term.Id)).Select(m => m.Term).ToList();
        if (removals.Count != removeIds.Count)
        {
            return Results.BadRequest("Bara kompetenser som saknas i filen kan tas bort. Ingenting sparades.");
        }

        var changedUpdates = plan.Updates.Where(u => u.HasChanges).ToList();
        if (plan.NewTerms.Count == 0 && changedUpdates.Count == 0 && plan.Merges.Count == 0 && removals.Count == 0)
        {
            return Results.BadRequest("Filen innehåller inga ändringar.");
        }

        var now = DateTimeOffset.UtcNow;
        var isRelational = db.Database.IsRelational();
        await using var transaction = isRelational ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {

            var movedLinks = await VocabularyMerge.RemoveAndCollectMovedLinksAsync(
                db, plan.Merges.Select(m => (m.Source, m.TargetId)).ToList(), removals, ct);

            foreach (var update in changedUpdates)
            {
                db.VocabularySynonyms.RemoveRange(update.SynonymsToRemove);
            }

            await db.SaveChangesAsync(ct);

            var heldNames = plan.Updates.ToDictionary(u => u.Term.NormalizedName, u => u.Term.Id, StringComparer.Ordinal);
            var renames = changedUpdates.Where(u => !string.Equals(u.NormalizedName, u.Term.NormalizedName, StringComparison.Ordinal)).ToList();
            if (renames.Any(u => heldNames.TryGetValue(u.NormalizedName, out var holder) && holder != u.Term.Id))
            {
                foreach (var update in renames)
                {
                    update.Term.NormalizedName = "~import-" + Guid.NewGuid().ToString("N");
                }

                await db.SaveChangesAsync(ct);
            }

            foreach (var update in changedUpdates)
            {
                update.Term.Name = update.Name;
                update.Term.NormalizedName = update.NormalizedName;
                update.Term.CaseSensitive = update.CaseSensitive;
                update.Term.UpdatedBy = currentUser.UserId;
                update.Term.UpdatedAt = now;
            }

            await db.SaveChangesAsync(ct);

            foreach (var added in plan.NewTerms)
            {
                db.VocabularyTerms.Add(new VocabularyTermEntity
                {
                    Id = added.Id,
                    Name = added.Name,
                    NormalizedName = added.NormalizedName,
                    CaseSensitive = added.CaseSensitive,
                    UpdatedBy = currentUser.UserId,
                    UpdatedAt = now,
                });
                AddSynonyms(added.Id, added.Synonyms);
            }

            foreach (var update in changedUpdates)
            {
                AddSynonyms(update.Term.Id, update.SynonymsToAdd);
            }

            db.AddRange(movedLinks);
            db.Set<VocabularyImportEntity>().Add(new VocabularyImportEntity
            {
                Id = Guid.NewGuid(),
                UserId = currentUser.UserId,
                CreatedAt = now,
                AddedCount = plan.NewTerms.Count,
                RenamedCount = preview.Renamed.Count,
                RemovedCount = removals.Count,
                MergedCount = plan.Merges.Count,
                SynonymsAddedCount = preview.SynonymChanges.Sum(c => c.Added.Count),
                SynonymsRemovedCount = preview.SynonymChanges.Sum(c => c.Removed.Count),
            });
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
                "Importen kunde inte sparas, och ingenting ändrades. Kompetenslistan kan ha ändrats samtidigt. Välj filen igen för en ny förhandsvisning.");
        }

        await vocabulary.ReloadAsync(CancellationToken.None);

        return Results.Ok(await LatestSummaryAsync(ct));
    }

    public async Task<IResult> LatestAsync(CancellationToken ct)
    {
        var denied = SuperAdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var latest = await LatestSummaryAsync(ct);
        return latest is null ? Results.NoContent() : Results.Ok(latest);
    }

    private async Task<VocabularyImportSummaryDto?> LatestSummaryAsync(CancellationToken ct)
    {
        var row = await db.Set<VocabularyImportEntity>().AsNoTracking()
            .OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync(ct);
        if (row is null)
        {
            return null;
        }

        var names = await UserDisplayNames.LoadAsync(db, [row.UserId], currentUser, ct);
        return new VocabularyImportSummaryDto(UserDisplayNames.Display(row.UserId, names), row.CreatedAt,
            row.AddedCount, row.RenamedCount, row.RemovedCount, row.MergedCount, row.SynonymsAddedCount, row.SynonymsRemovedCount);
    }

    private void AddSynonyms(Guid termId, IEnumerable<NamePair> synonyms)
    {
        foreach (var synonym in synonyms)
        {
            db.VocabularySynonyms.Add(new VocabularySynonymEntity
            {
                Id = Guid.NewGuid(),
                TermId = termId,
                Name = synonym.Name,
                NormalizedName = synonym.NormalizedName,
            });
        }
    }

    private sealed record NamePair(string Name, string NormalizedName);

    private sealed record FileRow(string Label, Guid? Id, string Name, string NormalizedName, bool CaseSensitive, List<NamePair> Synonyms);

    private sealed record NewTerm(Guid Id, string Name, string NormalizedName, bool CaseSensitive, List<NamePair> Synonyms);

    private sealed record TermUpdate(
        VocabularyTermEntity Term, string OldName, string Name, string NormalizedName, bool CaseSensitive,
        List<NamePair> SynonymsToAdd, List<VocabularySynonymEntity> SynonymsToRemove)
    {
        public bool Renamed => !string.Equals(OldName, Name, StringComparison.Ordinal);
        public bool CaseChanged => Term.CaseSensitive != CaseSensitive;
        public bool HasChanges => Renamed || CaseChanged || SynonymsToAdd.Count > 0 || SynonymsToRemove.Count > 0;
    }

    private sealed record Merge(VocabularyTermEntity Source, Guid TargetId, string TargetName, int CandidateCount, List<string> LostSynonyms);

    private sealed record MissingTerm(VocabularyTermEntity Term, int CandidateCount);

    private sealed class ImportPlan
    {
        public List<string> Errors { get; } = [];
        public List<NewTerm> NewTerms { get; } = [];
        public List<TermUpdate> Updates { get; } = [];
        public List<Merge> Merges { get; } = [];
        public List<MissingTerm> Missing { get; } = [];
    }

    private async Task<ImportPlan> BuildPlanAsync(JsonElement file, bool tracking, CancellationToken ct)
    {
        var plan = new ImportPlan();
        var rows = ParseRows(file, plan.Errors);

        var query = db.VocabularyTerms.Include(t => t.Synonyms).AsQueryable();
        var existing = await (tracking ? query : query.AsNoTracking()).ToListAsync(ct);
        var existingById = existing.ToDictionary(t => t.Id);

        var duplicateIds = rows.Where(r => r.Id is not null).GroupBy(r => r.Id!.Value).Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet();
        var valid = new List<FileRow>();
        foreach (var row in rows)
        {
            if (row.Id is { } id && duplicateIds.Contains(id))
            {
                plan.Errors.Add($"{row.Label}: samma ID står på flera rader.");
            }
            else if (row.Id is { } unknown && !existingById.ContainsKey(unknown))
            {
                plan.Errors.Add($"{row.Label}: ID:t finns inte i Trynet. Ta bort ID:t om det ska bli en ny kompetens.");
            }
            else
            {
                valid.Add(row);
            }
        }

        var idsInFile = valid.Where(r => r.Id is not null).Select(r => r.Id!.Value).ToHashSet();
        var synonymOwner = new Dictionary<string, FileRow>(StringComparer.Ordinal);
        foreach (var row in valid)
        {
            foreach (var synonym in row.Synonyms)
            {
                synonymOwner.TryAdd(synonym.NormalizedName, row);
            }
        }

        var missing = existing.Where(t => !idsInFile.Contains(t.Id)).ToList();
        var merged = missing.Where(t => synonymOwner.ContainsKey(t.NormalizedName)).ToList();
        var kept = missing.Except(merged).ToList();

        var taken = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var term in kept)
        {
            taken[term.NormalizedName] = $"kompetensen \"{term.Name}\", som saknas i filen men finns kvar i Trynet";
            foreach (var synonym in term.Synonyms)
            {
                taken[synonym.NormalizedName] = $"synonym till \"{term.Name}\", som saknas i filen men finns kvar i Trynet";
            }
        }

        foreach (var row in valid)
        {
            if (!taken.TryAdd(row.NormalizedName, $"kompetensen \"{row.Name}\""))
            {
                plan.Errors.Add($"{row.Label}: namnet finns redan som {taken[row.NormalizedName]}.");
            }
        }

        foreach (var row in valid)
        {
            foreach (var synonym in row.Synonyms)
            {
                if (!taken.TryAdd(synonym.NormalizedName, $"synonym till \"{row.Name}\""))
                {
                    plan.Errors.Add($"{row.Label}: synonymen \"{synonym.Name}\" finns redan som {taken[synonym.NormalizedName]}.");
                }
            }
        }

        if (plan.Errors.Count > 0)
        {
            return plan;
        }

        var usage = (await db.Set<CandidateSkillEntity>().GroupBy(s => s.TermId)
                .Select(g => new { TermId = g.Key, Count = g.Count() }).ToListAsync(ct))
            .ToDictionary(u => u.TermId, u => u.Count);

        var targetIdByRow = new Dictionary<FileRow, Guid>();
        foreach (var row in valid)
        {
            if (row.Id is { } id)
            {
                var term = existingById[id];
                var fileNames = row.Synonyms.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
                var currentNames = term.Synonyms.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
                plan.Updates.Add(new TermUpdate(term, term.Name, row.Name, row.NormalizedName, row.CaseSensitive,
                    row.Synonyms.Where(s => !currentNames.Contains(s.Name)).ToList(),
                    term.Synonyms.Where(s => !fileNames.Contains(s.Name)).ToList()));
                targetIdByRow[row] = id;
            }
            else
            {
                var newId = Guid.NewGuid();
                plan.NewTerms.Add(new NewTerm(newId, row.Name, row.NormalizedName, row.CaseSensitive, row.Synonyms));
                targetIdByRow[row] = newId;
            }
        }

        foreach (var term in merged)
        {
            var target = synonymOwner[term.NormalizedName];
            plan.Merges.Add(new Merge(term, targetIdByRow[target], target.Name, usage.GetValueOrDefault(term.Id),
                term.Synonyms.Where(s => !taken.ContainsKey(s.NormalizedName)).Select(s => s.Name).ToList()));
        }

        plan.Missing.AddRange(kept.Select(t => new MissingTerm(t, usage.GetValueOrDefault(t.Id))));
        return plan;
    }

    private static List<FileRow> ParseRows(JsonElement file, List<string> errors)
    {
        var rows = new List<FileRow>();
        if (file.ValueKind != JsonValueKind.Array)
        {
            errors.Add("Filen ska vara en lista med kompetenser, i samma format som exporten.");
            return rows;
        }

        var number = 0;
        foreach (var element in file.EnumerateArray())
        {
            number++;
            var label = $"Rad {number}";
            if (element.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{label}: raden är inte en kompetens.");
                continue;
            }

            var rawName = element.TryGetProperty("term", out var termValue) && termValue.ValueKind == JsonValueKind.String
                ? termValue.GetString()
                : null;
            var nameError = VocabularyNameRules.Validate(rawName, out var name, out var normalizedName);
            if (name.Length > 0)
            {
                label = name.Length <= 60 ? name : name[..60] + "…";
            }

            var ok = true;
            if (nameError is not null)
            {
                errors.Add(rawName is null ? $"{label}: term saknas." : $"{label}: {nameError}");
                ok = false;
            }

            Guid? id = null;
            if (element.TryGetProperty("id", out var idValue) && idValue.ValueKind != JsonValueKind.Null)
            {
                if (idValue.ValueKind == JsonValueKind.String && Guid.TryParse(idValue.GetString(), out var parsed))
                {
                    id = parsed;
                }
                else
                {
                    errors.Add($"{label}: ID:t är inte giltigt.");
                    ok = false;
                }
            }

            var caseSensitive = false;
            if (element.TryGetProperty("caseSensitive", out var caseValue))
            {
                if (caseValue.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    caseSensitive = caseValue.GetBoolean();
                }
                else
                {
                    errors.Add($"{label}: caseSensitive ska vara true eller false.");
                    ok = false;
                }
            }

            var synonyms = new List<NamePair>();
            if (!element.TryGetProperty("synonyms", out var synonymsValue) || synonymsValue.ValueKind != JsonValueKind.Array)
            {
                errors.Add($"{label}: synonyms saknas eller är inte en lista.");
                ok = false;
            }
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var synonymValue in synonymsValue.EnumerateArray())
                {
                    var rawSynonym = synonymValue.ValueKind == JsonValueKind.String ? synonymValue.GetString() : null;
                    var synonymError = VocabularyNameRules.Validate(rawSynonym, out var synonym, out var normalizedSynonym);
                    if (synonymError is not null)
                    {
                        errors.Add(rawSynonym is null || synonym.Length == 0
                            ? $"{label}: en synonym är tom eller inte text."
                            : $"{label}: synonymen \"{(synonym.Length <= 60 ? synonym : synonym[..60] + "…")}\": {synonymError}");
                        ok = false;
                    }
                    else if (string.Equals(normalizedSynonym, normalizedName, StringComparison.Ordinal))
                    {
                        errors.Add($"{label}: synonymen \"{synonym}\" är samma som kompetensens eget namn.");
                        ok = false;
                    }
                    else if (!seen.Add(normalizedSynonym))
                    {
                        errors.Add($"{label}: synonymen \"{synonym}\" står två gånger.");
                        ok = false;
                    }
                    else
                    {
                        synonyms.Add(new NamePair(synonym, normalizedSynonym));
                    }
                }
            }

            if (ok)
            {
                rows.Add(new FileRow(label, id, name, normalizedName, caseSensitive, synonyms));
            }
        }

        return rows;
    }

    private static VocabularyImportPreviewDto ToPreview(ImportPlan plan)
    {
        if (plan.Errors.Count > 0)
        {
            return new VocabularyImportPreviewDto(plan.Errors, [], [], [], [], [], [], "");
        }

        var preview = new VocabularyImportPreviewDto(
            [],
            plan.NewTerms.Select(t => t.Name).OrderBy(n => n, Swedish).ToList(),
            plan.Updates.Where(u => u.Renamed).OrderBy(u => u.OldName, Swedish)
                .Select(u => new VocabularyImportRenameDto(u.OldName, u.Name)).ToList(),
            plan.Updates.Where(u => u.CaseChanged).OrderBy(u => u.Name, Swedish)
                .Select(u => new VocabularyImportCaseChangeDto(u.Name, u.CaseSensitive)).ToList(),
            plan.Updates.Where(u => u.SynonymsToAdd.Count > 0 || u.SynonymsToRemove.Count > 0).OrderBy(u => u.Name, Swedish)
                .Select(u => new VocabularyImportSynonymChangeDto(u.Name,
                    u.SynonymsToAdd.Select(s => s.Name).OrderBy(n => n, Swedish).ToList(),
                    u.SynonymsToRemove.Select(s => s.Name).OrderBy(n => n, Swedish).ToList()))
                .Concat(plan.NewTerms.Where(t => t.Synonyms.Count > 0).OrderBy(t => t.Name, Swedish)
                    .Select(t => new VocabularyImportSynonymChangeDto(t.Name,
                        t.Synonyms.Select(s => s.Name).OrderBy(n => n, Swedish).ToList(), [])))
                .ToList(),
            plan.Merges.OrderBy(m => m.Source.Name, Swedish)
                .Select(m => new VocabularyImportMergeDto(m.Source.Name, m.TargetName, m.CandidateCount,
                    m.LostSynonyms.OrderBy(n => n, Swedish).ToList())).ToList(),
            plan.Missing.OrderBy(m => m.Term.Name, Swedish)
                .Select(m => new VocabularyImportMissingDto(m.Term.Id, m.Term.Name, m.CandidateCount)).ToList(),
            "");

        var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(preview));
        return preview with { Fingerprint = Convert.ToHexString(hash) };
    }
}
