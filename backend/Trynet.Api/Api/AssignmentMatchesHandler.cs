using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;

namespace Trynet.Api.Api;

public sealed class AssignmentMatchesHandler(
    TrynetDbContext db,
    ICandidateReader candidateReader,
    ICurrentUser currentUser,
    ICompetenceVocabulary vocabulary,
    AssignmentTermMatcher termMatcher,
    ILoggerFactory loggerFactory,
    Trynet.Api.Events.TrynetEventRecorder? events = null)
{
    public async Task<IResult> HandleAsync(Guid id, CancellationToken ct, bool includeSubcontractors = false)
    {

        var denied = MatchesAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        if (includeSubcontractors && AdminAuthorization.Check(currentUser) is { } subcontractorDenied)
            return subcontractorDenied;

        var assignment = await db.Assignments.FindAsync([id], ct);
        if (assignment is null)
        {
            return Results.NotFound();
        }

        if (!CandidateMatcher.CanAssess(assignment))
        {

            return Results.Ok(new AssignmentMatchesDto(
                Assessable: false, NotAssessableReason: CandidateMatcher.NotAssessableReason(assignment),
                Candidates: [], ZeroScoreCount: 0));
        }

        var assignmentTerms = termMatcher.Match(assignment.Title, assignment.Description, assignment.Company);

        var candidates = (await candidateReader.ListAsync(ct))
            .Where(c => !c.IsSubcontractor || (includeSubcontractors && currentUser.IsAdmin)).ToList();
        var logger = loggerFactory.CreateLogger("Trynet.Api.Matching.CandidateSkillResolution");

        var ranked = CandidateRanking.Rank(candidates, assignmentTerms, vocabulary, logger, events);

        var scored = ranked
            .Where(r => r.Score.Total > 0)
            .Select(r => new CandidateMatchDto(r.Candidate.Id, (r.Candidate.IsSubcontractor ? "(UK) " : "") + r.Candidate.Name, r.Score.Total, r.Score.Breakdown))
            .ToList();

        return Results.Ok(new AssignmentMatchesDto(
            Assessable: true, NotAssessableReason: null, Candidates: scored,
            ZeroScoreCount: ranked.Count - scored.Count));
    }
}
