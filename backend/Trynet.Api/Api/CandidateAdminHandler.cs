using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record NewCompetenceRequest(string? Key, string? Name);

public sealed record CompetencePromotionRequest(string? Key, Guid TermId, Guid SynonymId);

public sealed record SaveCandidateRequest(string? Name, string? Description,
    Guid[]? TermIds, bool IsActive = true, Guid? Version = null,
    NewCompetenceRequest[]? NewTerms = null, CompetencePromotionRequest[]? Promotions = null,
    WorkExperienceEntry?[]? WorkExperiences = null, string?[]? Educations = null, string?[]? Certificates = null, bool? IsSubcontractor = null,
    string? HomeLocation = null);
public sealed record CreatedCompetenceDto(string Key, Guid Id, string Name);

public sealed record CandidateAdminDto(Guid Id, string ConsultantId, string Name, string Description,
    IReadOnlyList<WorkExperienceEntry> WorkExperiences, IReadOnlyList<string> Educations, IReadOnlyList<string> Certificates,
    Guid[] TermIds, bool IsActive, Guid Version, DateTimeOffset UpdatedAt,
    IReadOnlyList<CreatedCompetenceDto>? CreatedTerms = null, Guid? AccountKey = null, string? AccountName = null, bool IsSubcontractor = false,
    string HomeLocation = "");

public sealed record CandidateAdminSummary(Guid Id, string ConsultantId, string Name, bool IsActive, DateTimeOffset UpdatedAt, bool IsOwn = false, bool IsSubcontractor = false);

public sealed record CompetenceChangeErrorDto(string Code, string Key, string Name, string Message);

public sealed record CandidateAccountDto(Guid Key, string Name, string? ConsultantId);

public sealed record SetCandidateAccountRequest(Guid? AccountKey);
public sealed record CandidateAccountLinkDto(Guid? AccountKey, string? AccountName);

public sealed class CandidateAdminHandler(TrynetDbContext db, ICurrentUser currentUser, IConsultantIdAllocator consultantIds,
    DatabaseCompetenceVocabulary vocabulary, TimeProvider? timeProvider = null)
{
    private readonly CandidateProfileWriter writer = new(db, currentUser, consultantIds, vocabulary, timeProvider);

    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var userId = currentUser.UserId;
        var profiles = await db.CandidateProfiles.AsNoTracking()
            .Select(p => new CandidateAdminSummary(p.Id, p.ConsultantId, p.Name, p.IsActive, p.UpdatedAt, p.OwnerUserId == userId, p.IsSubcontractor)).ToListAsync(ct);
        return Results.Ok(profiles.OrderBy(p => p.Name, StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"), true)).ToArray());
    }

    public async Task<IResult> GetAsync(Guid id, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var profile = await db.CandidateProfiles.Include(p => p.Skills).AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (profile is null) return Results.NotFound();
        var account = profile.OwnerUserId is null ? null
            : await db.UserDisplayNames.AsNoTracking().SingleOrDefaultAsync(u => u.UserId == profile.OwnerUserId, ct);
        return Results.Ok(CandidateProfileWriter.ToDto(profile) with { AccountKey = account?.AccountKey, AccountName = account?.DisplayName });
    }

    public async Task<IResult> CreateAsync(SaveCandidateRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        return await writer.CreateAsync(request, ownerUserId: null, id => $"/admin/candidates/{id}", ct);
    }

    public async Task<IResult> UpdateAsync(Guid id, SaveCandidateRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        if (CandidateProfileWriter.MissingVersion(request)) return CandidateProfileWriter.MissingVersionResult();
        var profile = await db.CandidateProfiles.Include(p => p.Skills).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (profile is null) return Results.NotFound();
        return await writer.UpdateAsync(profile, request, request.IsActive, ct);
    }

    public async Task<IResult> ListAccountsAsync(CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var accounts = await db.UserDisplayNames.AsNoTracking().Select(u => new { u.UserId, u.AccountKey, u.DisplayName }).ToListAsync(ct);
        var owners = await db.CandidateProfiles.AsNoTracking().Where(p => p.OwnerUserId != null)
            .ToDictionaryAsync(p => p.OwnerUserId!, p => p.ConsultantId, ct);
        return Results.Ok(accounts
            .Select(a => new CandidateAccountDto(a.AccountKey, a.DisplayName, owners.GetValueOrDefault(a.UserId)))
            .OrderBy(a => a.Name, StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"), true)).ToArray());
    }

    public async Task<IResult> SetAccountAsync(Guid id, SetCandidateAccountRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var profile = await db.CandidateProfiles.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (profile is null) return Results.NotFound();
        if (profile.IsSubcontractor && request.AccountKey is not null)
            return Results.Conflict("Underkonsulter kan inte kopplas till inloggningskonton.");
        UserDisplayNameEntity? account = null;
        if (request.AccountKey is { } key)
        {
            account = await db.UserDisplayNames.AsNoTracking().SingleOrDefaultAsync(u => u.AccountKey == key, ct);
            if (account is null) return Results.BadRequest("Kontot finns inte. Läs in sidan igen.");
            var other = await db.CandidateProfiles.AsNoTracking()
                .Where(p => p.OwnerUserId == account.UserId && p.Id != id).Select(p => p.ConsultantId).FirstOrDefaultAsync(ct);
            if (other is not null) return AccountTaken(account.DisplayName, other);
        }
        profile.SetOwner(account?.UserId);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CandidateProfileWriter.VersionConflict();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: CandidateProfileWriter.OwnerIndexName })
        {

            return AccountTaken(account!.DisplayName, null);
        }
        return Results.Ok(new CandidateAccountLinkDto(account?.AccountKey, account?.DisplayName));
    }

    private static IResult AccountTaken(string name, string? consultantId) => Results.Conflict(new
    {
        code = "account-taken",
        message = consultantId is null ? $"{name} är redan kopplad till en annan profil."
            : $"{name} är redan kopplad till profil {consultantId}. Ta bort den kopplingen först.",
    });
}
