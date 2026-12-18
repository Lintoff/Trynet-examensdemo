using Microsoft.EntityFrameworkCore;
using Trynet.Api.Ai;
using Trynet.Api.Candidates;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;
using Trynet.Api.Events;

namespace Trynet.Api.Api;

public sealed record TopAssignmentDto(
    Guid AssignmentId, string Title, string? Url, AssignmentSource Source, string? MailBroker,
    DateTimeOffset Date, int MatchCount, IReadOnlyList<string> MatchedCompetences,
    AssignmentAiAnalysisDto? Analysis = null);

public sealed record CandidateTopAssignmentsDto(
    string ConsultantId, string Name, bool IsSubcontractor, IReadOnlyList<TopAssignmentDto> Assignments);

public sealed class CandidateTopAssignmentsHandler(
    TrynetDbContext db,
    ICandidateReader candidateReader,
    ICurrentUser currentUser,
    TopAssignmentsSelector selector,
    IndividualAiAnalysisService analyses,
    ILogger<CandidateTopAssignmentsHandler> logger,
    TrynetEventRecorder? events = null)
{
    public async Task<IResult> GetAsync(Guid id, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;

        var (candidate, refused) = await AuthorizedCandidateAsync(id, ct);
        if (candidate is null) return refused!;

        var top = await selector.SelectAsync(candidate, ct);
        var saved = await CurrentAnalysesAsync(candidate, top, ct);
        var myRatings = await MyRatingsAsync(saved.Values.Select(a => a.Id).ToList(), ct);
        return Results.Ok(new CandidateTopAssignmentsDto(
            candidate.Id, candidate.Name, candidate.IsSubcontractor,
            top.Select(t => new TopAssignmentDto(
                t.Assignment.Id, t.Assignment.Title, t.Assignment.Url, t.Assignment.Source, t.Assignment.MailBroker,
                t.Date, t.Score.Total, t.Score.Breakdown.Select(l => l.Description).ToList(),
                saved.TryGetValue(t.Assignment.Id, out var analysis)
                    ? ToDto(analysis, candidate, myRatings, reused: true, saved: true)
                    : null)).ToList()));
    }

    public async Task<IResult> AnalyzeAsync(Guid id, Guid assignmentId, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;

        var (candidate, refused) = await AuthorizedCandidateAsync(id, ct);
        if (candidate is null) return refused!;

        var row = (await selector.SelectAsync(candidate, ct)).FirstOrDefault(t => t.Assignment.Id == assignmentId);
        var assignment = row is null ? null : await db.Assignments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == assignmentId, ct);
        if (row is null || assignment is null) return Results.NotFound();

        IndividualAnalysisOutcome outcome;
        try
        {
            outcome = await analyses.RunAsync(candidate, assignment, row.Score.Total, currentUser.UserId, ct);
        }
        catch (Exception ex) when (ex is AiClientException or AiResponseInvalidException or CandidateMaskingTimeoutException)
        {

            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.AiIndividualFailed)
                { AssignmentId = assignmentId, ConsultantId = candidate.Id }.From(ex), ex,
                "Den enskilda AI-analysen misslyckades för uppdrag {AssignmentId}, HTTP-status {HttpStatus}", assignmentId, HttpFailure.StatusOf(ex));
            return Results.Problem("AI-analysen misslyckades. Försök igen om en stund.", statusCode: 502);
        }

        var myRatings = outcome.Reused ? await MyRatingsAsync([outcome.Analysis.Id], ct) : [];
        return Results.Ok(ToDto(outcome.Analysis, candidate, myRatings, outcome.Reused, outcome.Saved));
    }

    private async Task<(Candidate? Candidate, IResult? Refused)> AuthorizedCandidateAsync(Guid id, CancellationToken ct)
    {
        var profile = await db.CandidateProfiles.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new { p.ConsultantId, p.IsActive, p.IsSubcontractor, p.OwnerUserId })
            .SingleOrDefaultAsync(ct);
        if (profile is null) return (null, Results.NotFound());

        if (!currentUser.IsAdmin)
        {

            if (profile.IsSubcontractor) return (null, Results.NotFound());
            if (profile.OwnerUserId != currentUser.UserId) return (null, Results.StatusCode(403));
        }

        if (!profile.IsActive) return (null, Results.NotFound());

        var candidate = await candidateReader.GetAsync(profile.ConsultantId, ct);
        return candidate is null ? (null, Results.NotFound()) : (candidate, null);
    }

    private async Task<IReadOnlyDictionary<Guid, AiAnalysisEntity>> CurrentAnalysesAsync(
        Candidate candidate, IReadOnlyList<TopAssignment> top, CancellationToken ct)
    {
        var ids = top.Select(t => t.Assignment.Id).ToList();
        var assignments = await db.Assignments.AsNoTracking().Where(a => ids.Contains(a.Id)).ToListAsync(ct);
        try
        {
            return await analyses.FindCurrentAsync(candidate, assignments, ct);
        }
        catch (CandidateMaskingTimeoutException)
        {
            return new Dictionary<Guid, AiAnalysisEntity>();
        }
    }

    private async Task<Dictionary<Guid, AiCandidateRating>> MyRatingsAsync(IReadOnlyList<Guid> analysisIds, CancellationToken ct)
    {
        if (analysisIds.Count == 0) return [];
        var userId = currentUser.UserId;
        return await db.AiCandidateRatings.AsNoTracking()
            .Where(r => analysisIds.Contains(r.AnalysisId) && r.UserId == userId)
            .ToDictionaryAsync(r => r.AnalysisId, r => r.Rating, ct);
    }

    private static AssignmentAiAnalysisDto ToDto(
        AiAnalysisEntity analysis, Candidate candidate, IReadOnlyDictionary<Guid, AiCandidateRating> myRatings, bool reused, bool saved) => new(
        Assessable: true,
        NotAssessableReason: null,
        IsFake: analysis.IsFake,
        ModelId: analysis.ModelId,
        PromptVersion: analysis.PromptVersion,
        Basis: analysis.ListingBasis,
        ListingGaps: analysis.ListingGaps,
        AbstainAll: analysis.AbstainAll,
        AbstainReason: analysis.AbstainReason,
        Candidates: analysis.Candidates.OrderBy(c => c.Position).Select(c => new AiAnalysisCandidateDto(
            c.ConsultantId,
            (candidate.IsSubcontractor ? "(UK) " : "") + candidate.Name,
            c.KeywordScore,
            c.Recommendation,
            c.Rationale,
            c.SupportingSkills,
            c.Gaps,
            myRatings.TryGetValue(analysis.Id, out var rating) ? AiAnalysisFeedbackHandler.FormatRating(rating) : null)).ToList(),
        AnalyzedCandidateCount: analysis.AnalyzedCandidateCount,
        RankedCandidateCount: analysis.RankedCandidateCount,
        AnalysisId: saved ? analysis.Id : null,
        CreatedAt: analysis.CreatedAt,
        Reused: reused);
}
