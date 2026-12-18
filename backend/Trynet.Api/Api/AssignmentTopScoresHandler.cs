using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;
using Trynet.Api.Events;

namespace Trynet.Api.Api;

public sealed class AssignmentTopScoresHandler(
    TrynetDbContext db,
    ICandidateReader candidateReader,
    ICurrentUser currentUser,
    ICompetenceVocabulary vocabulary,
    AssignmentSnapshotCache snapshots,
    ILoggerFactory loggerFactory,
    TrynetEventRecorder? events = null)
{
    public async Task<IResult> HandleAsync(string? candidate, CancellationToken ct, bool includeSubcontractors = false)
    {
        var denied = MatchesAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        if (includeSubcontractors && AdminAuthorization.Check(currentUser) is { } subcontractorDenied)
            return subcontractorDenied;

        if (!string.IsNullOrEmpty(candidate) && AdminAuthorization.Check(currentUser) is { } notAdmin)
        {
            return notAdmin;
        }

        var assignments = (await snapshots.GetAsync(db, ct)).Items;

        IReadOnlyList<Candidate> candidates = assignments.Any(a => a.CanAssess)
            ? await candidateReader.ListAsync(ct)
            : [];
        var logger = loggerFactory.CreateLogger("Trynet.Api.Matching.CandidateSkillResolution");
        var profiles = candidates
            .Where(c => !c.IsSubcontractor || (includeSubcontractors && currentUser.IsAdmin))
            .Where(c => string.IsNullOrEmpty(candidate) || c.Id == candidate)
            .Select(c => c.ToMatchable(vocabulary, logger, events)).ToList();

        var result = assignments
            .Select(a => new AssignmentTopScoreDto(a.Dto.Id, TopScore(a)))
            .ToList();
        return Results.Ok(result);

        int? TopScore(AssignmentSnapshotCache.SnapshotItem assignment)
        {
            if (!assignment.CanAssess)
            {
                return null;
            }

            return CandidateMatcher.BestMatch(profiles, assignment.Dto.MatchedTerms);
        }
    }
}

public sealed record AssignmentTopScoreDto(Guid AssignmentId, int? TopScore);
