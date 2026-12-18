using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Candidates;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record CandidateProfileDto(Guid Id, string ConsultantId, string Name, string Description,
    IReadOnlyList<WorkExperienceEntry> WorkExperiences, IReadOnlyList<string> Educations, IReadOnlyList<string> Certificates,
    IReadOnlyList<string> Skills, bool IsActive, bool IsSubcontractor = false, string HomeLocation = "");

public sealed class CandidateReadHandler(TrynetDbContext db, ICurrentUser currentUser)
{
    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var userId = currentUser.UserId;
        var profiles = await Visible()
            .Select(p => new CandidateAdminSummary(p.Id, p.ConsultantId, p.Name, p.IsActive, p.UpdatedAt, p.OwnerUserId == userId, p.IsSubcontractor)).ToListAsync(ct);
        return Results.Ok(profiles.OrderBy(p => p.Name, StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"), true)).ToArray());
    }

    public async Task<IResult> GetAsync(Guid id, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var profile = await Visible().Where(p => p.Id == id).Select(p => new
        {
            p.IsSubcontractor, p.Id, p.ConsultantId, p.Name, p.Description, p.WorkExperiences, p.Educations, p.Certificates, p.IsActive, p.HomeLocation,
            Skills = p.Skills.Select(s => s.Term.Name).ToList(),
        }).SingleOrDefaultAsync(ct);
        if (profile is null) return Results.NotFound();
        return Results.Ok(new CandidateProfileDto(profile.Id, profile.ConsultantId, profile.Name, profile.Description,
            profile.WorkExperiences, profile.Educations, profile.Certificates,
            profile.Skills.Order(StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"), true)).ToList(), profile.IsActive, profile.IsSubcontractor,
            profile.HomeLocation));
    }

    private IQueryable<CandidateProfileEntity> Visible()
    {
        var userId = currentUser.UserId;
        return currentUser.IsAdmin
            ? db.CandidateProfiles.AsNoTracking()
            : db.CandidateProfiles.AsNoTracking().Where(p => !p.IsSubcontractor && (p.IsActive || p.OwnerUserId == userId));
    }
}
