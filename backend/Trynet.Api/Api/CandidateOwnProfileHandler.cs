using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record OwnProfileSynonymDto(Guid Id, string Name);

public sealed record OwnProfileTermDto(Guid Id, string Name, IReadOnlyList<OwnProfileSynonymDto> Synonyms);

public sealed class CandidateOwnProfileHandler(TrynetDbContext db, ICurrentUser currentUser, IConsultantIdAllocator consultantIds,
    DatabaseCompetenceVocabulary vocabulary, TimeProvider? timeProvider = null)
{
    private readonly CandidateProfileWriter writer = new(db, currentUser, consultantIds, vocabulary, timeProvider);

    public async Task<IResult> GetAsync(CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var profile = await Own().Include(p => p.Skills).AsNoTracking().SingleOrDefaultAsync(ct);
        return profile is null ? NoProfile() : Results.Ok(CandidateProfileWriter.ToDto(profile));
    }

    public async Task<IResult> VocabularyAsync(CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var terms = await db.VocabularyTerms.Include(t => t.Synonyms).AsNoTracking().ToListAsync(ct);
        var comparer = StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"), false);
        return Results.Ok(terms.OrderBy(t => t.Name, comparer)
            .Select(t => new OwnProfileTermDto(t.Id, t.Name,
                t.Synonyms.OrderBy(s => s.Name, comparer).Select(s => new OwnProfileSynonymDto(s.Id, s.Name)).ToList()))
            .ToList());
    }

    public async Task<IResult> CreateAsync(SaveCandidateRequest request, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        if (request.IsSubcontractor == true) return Results.StatusCode(403);
        if (PromotionDenied(request) is { } promotionDenied) return promotionDenied;
        if (await Own().AnyAsync(ct)) return CandidateProfileWriter.OwnProfileExists();

        return await writer.CreateAsync(request with { IsActive = true }, currentUser.UserId, _ => "/candidates/me", ct, Notify(created: true));
    }

    public async Task<IResult> UpdateAsync(SaveCandidateRequest request, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        if (request.IsSubcontractor == true) return Results.StatusCode(403);
        if (PromotionDenied(request) is { } promotionDenied) return promotionDenied;
        if (CandidateProfileWriter.MissingVersion(request)) return CandidateProfileWriter.MissingVersionResult();
        var profile = await Own().Include(p => p.Skills).SingleOrDefaultAsync(ct);
        if (profile is null) return NoProfile();
        if (!profile.IsActive) return Inactive();

        return await writer.UpdateAsync(profile, request, isActive: true, ct, Notify(created: false));
    }

    public Task<bool> HasProfileAsync(CancellationToken ct) => Own().AnyAsync(ct);

    private Action<CandidateProfileEntity> Notify(bool created) => profile =>
        db.Notices.Add(NoticeHandler.OwnProfileNotice(profile.Id, created, currentUser.UserId, (timeProvider ?? TimeProvider.System).GetUtcNow()));

    private IQueryable<CandidateProfileEntity> Own()
    {
        var userId = currentUser.UserId;
        return db.CandidateProfiles.Where(p => p.OwnerUserId == userId && !p.IsSubcontractor);
    }

    private IResult? PromotionDenied(SaveCandidateRequest request) =>
        request.Promotions is { Length: > 0 } && AdminAuthorization.Check(currentUser) is not null ? Results.StatusCode(403) : null;

    private static IResult NoProfile() => Results.NotFound(new
    {
        code = "no-own-profile", message = "Du har ingen profil ännu. Tryck på Skapa min profil."
    });

    private static IResult Inactive() => Results.Conflict(new
    {
        code = "own-profile-inactive", message = "Din profil är inaktiv och kan inte ändras. Kontakta admin."
    });
}
