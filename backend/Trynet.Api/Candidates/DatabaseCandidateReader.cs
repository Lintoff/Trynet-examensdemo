using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Candidates;

public sealed class DatabaseCandidateReader(TrynetDbContext db, ICurrentUser currentUser, TimeProvider? timeProvider = null) : ICandidateReader
{
    private IQueryable<CandidateProfileEntity> Profiles()
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId) || !currentUser.IsInMatchingGroup)
            throw new UnauthorizedAccessException("Kandidatläsning kräver inloggning och matchningsbehörighet.");
        return db.CandidateProfiles.AsNoTracking().Where(p => p.IsActive && (!p.IsSubcontractor || currentUser.IsAdmin));
    }

    private static async Task<List<Candidate>> ReadAsync(
        IQueryable<CandidateProfileEntity> profiles, TimeProvider? timeProvider, CancellationToken ct)
    {

        var ordered = profiles.OrderBy(p => p.ConsultantId.Length).ThenBy(p => p.ConsultantId);
        var today = DateOnly.FromDateTime((timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        var rows = await ordered.Select(p => new
        {
            p.IsSubcontractor, p.ConsultantId, p.Name, p.HomeLocation, p.Description, p.WorkExperiences, p.Educations, p.Certificates,
            Skills = p.Skills.OrderBy(s => s.Term.Name).Select(s => s.Term.Name).ToArray(),
        }).ToListAsync(ct);
        return rows.Select(p => new Candidate(
            p.ConsultantId, p.Name, string.IsNullOrWhiteSpace(p.HomeLocation) ? null : p.HomeLocation, p.Skills, p.Description, null, false, null,
            p.WorkExperiences.Select(w => new CandidateWorkExperience(w.Title, w.Company, CandidateProfileLists.Period(w, today))).ToList(),
            p.Educations, p.Certificates, p.IsSubcontractor)).ToList();
    }

    public async Task<IReadOnlyList<Candidate>> ListAsync(CancellationToken ct) =>
        await ReadAsync(Profiles(), timeProvider, ct);

    public async Task<Candidate?> GetAsync(string id, CancellationToken ct) =>
        (await ReadAsync(Profiles().Where(p => p.ConsultantId == id), timeProvider, ct)).SingleOrDefault();

    internal static async Task<IReadOnlyList<Candidate>> ReadAllActiveWithoutUserAsync(
        TrynetDbContext db, TimeProvider timeProvider, CancellationToken ct) =>
        await ReadAsync(db.CandidateProfiles.AsNoTracking().Where(p => p.IsActive), timeProvider, ct);
}
