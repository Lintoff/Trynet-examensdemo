using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed class CandidateProfileWriter(TrynetDbContext db, ICurrentUser currentUser, IConsultantIdAllocator consultantIds,
    DatabaseCompetenceVocabulary vocabulary, TimeProvider? timeProvider = null)
{
    private const string CompetenceErrorCode = "competence-change-error";
    private const int MaxKeyLength = 64;

    public const string OwnerIndexName = "ix_candidate_profiles_owner_user_id";

    private sealed record PlannedTerm(string Key, VocabularyTermEntity Term, VocabularySynonymEntity? Synonym, VocabularyTermEntity? From);

    public async Task<IResult> CreateAsync(SaveCandidateRequest request, string? ownerUserId, Func<Guid, string> location, CancellationToken ct,
        Action<CandidateProfileEntity>? beforeSave = null)
    {
        if (await ValidateAsync(request, ct) is { } error) return error;
        if (ValidateLists(request, out var lists) is { } listError) return listError;
        var (planned, planError) = await PlanCompetencesAsync(request, ct);
        if (planError is not null) return planError;

        var termIds = AddPlanned(planned, request.TermIds!);
        var profile = CandidateProfileEntity.Create(await consultantIds.NextAsync(ct), request.Name!, request.Description!,
            termIds, currentUser.UserId, DateTimeOffset.UtcNow, lists, ownerUserId, request.HomeLocation);
        if (!request.IsActive)
            profile.Update(profile.Version, profile.Name, profile.Description, termIds, false, currentUser.UserId, DateTimeOffset.UtcNow, lists,
                profile.HomeLocation);
        profile.SetSubcontractor(request.IsSubcontractor ?? false);
        db.CandidateProfiles.Add(profile);
        beforeSave?.Invoke(profile);
        if (await SaveAsync(planned, ct) is { } conflict) return conflict;
        return Results.Created(location(profile.Id), ToDto(profile, planned));
    }

    public async Task<IResult> UpdateAsync(CandidateProfileEntity profile, SaveCandidateRequest request, bool isActive, CancellationToken ct,
        Action<CandidateProfileEntity>? beforeSave = null)
    {
        if (profile.Version != request.Version) return VersionConflict();
        if (request.IsSubcontractor == true && profile.OwnerUserId is not null)
            return Results.Conflict("Ta bort kontokopplingen innan profilen blir underkonsult.");
        if (await ValidateAsync(request, ct) is { } error) return error;
        if (ValidateLists(request, out var lists) is { } listError) return listError;
        var (planned, planError) = await PlanCompetencesAsync(request, ct);
        if (planError is not null) return planError;
        profile.Update(request.Version!.Value, request.Name!, request.Description!,
            AddPlanned(planned, request.TermIds!), isActive, currentUser.UserId, DateTimeOffset.UtcNow, lists, request.HomeLocation);
        profile.SetSubcontractor(request.IsSubcontractor ?? profile.IsSubcontractor);
        beforeSave?.Invoke(profile);
        if (await SaveAsync(planned, ct) is { } conflict) return conflict;
        return Results.Ok(ToDto(profile, planned));
    }

    public static bool MissingVersion(SaveCandidateRequest request) => request.Version is null || request.Version == Guid.Empty;

    public static IResult MissingVersionResult() => Results.BadRequest("Profilens version saknas. Läs in profilen igen.");

    private async Task<IResult?> ValidateAsync(SaveCandidateRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200)
            return Results.BadRequest("Ange ett namn med högst 200 tecken.");

        if (request.Description is null || request.TermIds is null || request.HomeLocation is null
            || request.WorkExperiences is null || request.Educations is null || request.Certificates is null)
            return Results.BadRequest("Bostadsort, fritext, kompetenser, arbetslivserfarenhet, utbildning och certifikat måste finnas med. De får vara tomma. Ladda om sidan och försök igen.");
        if (request.HomeLocation.Trim().Length > CandidateProfileEntity.HomeLocationMaxLength)
            return Results.BadRequest($"Bostadsorten får vara högst {CandidateProfileEntity.HomeLocationMaxLength} tecken.");
        var ids = request.TermIds.Distinct().ToArray();
        if (ids.Contains(Guid.Empty) || await db.VocabularyTerms.CountAsync(t => ids.Contains(t.Id), ct) != ids.Length)
            return Results.BadRequest(new { code = "vocabulary-conflict", message = "En vald kompetens finns inte längre. Läs in kompetenslistan igen." });
        return null;
    }

    private IResult? ValidateLists(SaveCandidateRequest request, out CandidateProfileListsInput lists)
    {
        var today = DateOnly.FromDateTime((timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        var error = CandidateProfileLists.Normalize(request.WorkExperiences!, request.Educations!, request.Certificates!, today,
            out var work, out var educations, out var certificates);
        lists = new CandidateProfileListsInput(work, educations, certificates);
        return error is null ? null : Results.BadRequest(error);
    }

    private async Task<(List<PlannedTerm> Planned, IResult? Error)> PlanCompetencesAsync(SaveCandidateRequest request, CancellationToken ct)
    {
        var newTerms = request.NewTerms ?? [];
        var promotions = request.Promotions ?? [];
        var keys = newTerms.Select(n => n?.Key).Concat(promotions.Select(p => p?.Key)).ToList();
        if (keys.Any(k => string.IsNullOrWhiteSpace(k) || k.Length > MaxKeyLength) || keys.Distinct(StringComparer.Ordinal).Count() != keys.Count)
            return ([], Results.BadRequest("De nya kompetenserna i formuläret kunde inte läsas. Ladda om sidan och försök igen."));

        var planned = new List<PlannedTerm>();
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow;

        foreach (var item in newTerms)
        {
            if (VocabularyNameRules.Validate(item.Name, out var typed, out var normalized) is { } invalid)
                return ([], Results.BadRequest(CompetenceError(item.Key!, typed, invalid)));

            var name = VocabularyNameRules.CapitalizeFirst(typed);
            if (await NameErrorAsync(item.Key!, name, normalized, seen, null, ct) is { } nameError) return ([], nameError);
            planned.Add(new PlannedTerm(item.Key!, NewTerm(name, normalized, false, now), null, null));
        }

        foreach (var item in promotions)
        {
            var from = await db.VocabularyTerms.FirstOrDefaultAsync(t => t.Id == item.TermId, ct);
            var synonym = from is null ? null
                : await db.VocabularySynonyms.FirstOrDefaultAsync(s => s.Id == item.SynonymId && s.TermId == item.TermId, ct);
            if (synonym is null)
                return ([], Results.Conflict(CompetenceError(item.Key!, "",
                    "Synonymen finns inte längre kvar under den kompetensen. Någon kan ha ändrat kompetenslistan.")));
            if (await NameErrorAsync(item.Key!, synonym.Name, synonym.NormalizedName, seen, synonym.Id, ct) is { } nameError) return ([], nameError);

            planned.Add(new PlannedTerm(item.Key!, VocabularyMerge.NewTermFromSynonym(synonym, from!, currentUser.UserId, now), synonym, from));
        }

        return (planned, null);
    }

    private async Task<IResult?> NameErrorAsync(string key, string name, string normalized, Dictionary<string, string> seen,
        Guid? movedSynonymId, CancellationToken ct)
    {
        if (seen.TryGetValue(normalized, out var earlier))
            return Results.Conflict(CompetenceError(key, name, $"”{earlier}” finns redan bland kompetenserna du lägger till. Kryssa ur den ena."));
        seen[normalized] = name;
        var conflict = await VocabularyNameRules.FindConflictAsync(db, normalized, excludeTermId: null, ct, excludeSynonymId: movedSynonymId);
        return conflict is null ? null : Results.Conflict(CompetenceError(key, name, ConflictMessage(conflict)));
    }

    private static string ConflictMessage(VocabularyNameConflict conflict) => conflict.IsTerm
        ? $"”{conflict.ExistingName}” finns redan i kompetenslistan. Kryssa ur den nya och välj den befintliga."
        : $"”{conflict.ExistingName}” finns redan som synonym till {conflict.TermName}. Kryssa ur den nya och välj {conflict.TermName}.";

    private VocabularyTermEntity NewTerm(string name, string normalized, bool caseSensitive, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), Name = name, NormalizedName = normalized, CaseSensitive = caseSensitive,
        UpdatedBy = currentUser.UserId, UpdatedAt = now,
    };

    private Guid[] AddPlanned(List<PlannedTerm> planned, Guid[] termIds)
    {
        foreach (var p in planned)
        {
            if (p.Synonym is not null) VocabularyMerge.Promote(db, p.Term, p.Synonym, p.From!);
            else db.VocabularyTerms.Add(p.Term);
        }
        return termIds.Concat(planned.Select(p => p.Term.Id)).ToArray();
    }

    private async Task<IResult?> SaveAsync(List<PlannedTerm> planned, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {

            var removed = ex.Entries.Select(e => e.Entity).OfType<VocabularySynonymEntity>().FirstOrDefault();
            var moved = planned.FirstOrDefault(p => p.Synonym is not null && removed is not null && p.Synonym.Id == removed.Id);
            return moved is null ? VersionConflict() : Results.Conflict(CompetenceError(moved.Key, moved.Term.Name,
                "Synonymen finns inte längre kvar under den kompetensen. Någon kan ha ändrat kompetenslistan."));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return VocabularyChanged();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: OwnerIndexName })
        {

            return OwnProfileExists();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: VocabularyNameRules.TermIndexName or VocabularyNameRules.SynonymIndexName })
        {

            foreach (var p in planned)
            {
                var conflict = await VocabularyNameRules.FindConflictAsync(db, p.Term.NormalizedName, null, CancellationToken.None, p.Synonym?.Id);
                if (conflict is not null) return Results.Conflict(CompetenceError(p.Key, p.Term.Name, ConflictMessage(conflict)));
            }
            return VocabularyChanged();
        }

        if (planned.Count > 0) await vocabulary.ReloadAsync(CancellationToken.None);
        return null;
    }

    private static CompetenceChangeErrorDto CompetenceError(string key, string name, string message) =>
        new(CompetenceErrorCode, key, name, message);

    private static IResult VocabularyChanged() => Results.Conflict(new
    {
        code = "vocabulary-conflict", message = "Kompetenslistan ändrades under sparandet. Läs in den igen och försök på nytt."
    });

    public static IResult VersionConflict() => Results.Conflict(new
    {
        code = "candidate-version-conflict",
        message = "Någon annan har ändrat profilen. Dina ändringar är inte sparade. Läs in den senaste versionen innan du redigerar vidare."
    });

    public static IResult OwnProfileExists() => Results.Conflict(new
    {
        code = "own-profile-exists", message = "Du har redan en profil. Läs in sidan igen och tryck på Min profil."
    });

    public static CandidateAdminDto ToDto(CandidateProfileEntity p) => ToDto(p, null);

    private static CandidateAdminDto ToDto(CandidateProfileEntity p, List<PlannedTerm>? planned) => new(p.Id, p.ConsultantId, p.Name,
        p.Description, p.WorkExperiences, p.Educations, p.Certificates, p.Skills.Select(s => s.TermId).ToArray(), p.IsActive, p.Version, p.UpdatedAt,
        planned?.Select(t => new CreatedCompetenceDto(t.Key, t.Term.Id, t.Term.Name)).ToList() ?? [], IsSubcontractor: p.IsSubcontractor,
        HomeLocation: p.HomeLocation);
}
