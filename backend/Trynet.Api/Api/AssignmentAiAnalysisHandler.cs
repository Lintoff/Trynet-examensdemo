using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trynet.Api.Ai;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;
using Trynet.Api.Events;

namespace Trynet.Api.Api;

public sealed class AssignmentAiAnalysisHandler(
    TrynetDbContext db,
    ICandidateReader candidateReader,
    ICurrentUser currentUser,
    ICompetenceVocabulary vocabulary,
    AssignmentTermMatcher termMatcher,
    ICandidateMasker masker,
    IAiClient aiClient,
    ResolvedAiClientKind aiClientKind,
    AiAnalysisIdentity aiIdentity,
    IOptions<AiAnalysisOptions> analysisOptions,
    ILoggerFactory loggerFactory,
    TimeProvider timeProvider,
    TrynetEventRecorder? events = null)
{
    public async Task<IResult> HandleAsync(Guid id, CancellationToken ct, bool includeSubcontractors = false)
    {

        var denied = UserAuthorization.Check(currentUser);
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
            return Results.Ok(NotAssessable(CandidateMatcher.NotAssessableReason(assignment)));
        }

        var assignmentTerms = termMatcher.Match(assignment.Title, assignment.Description, assignment.Company);
        var candidates = (await candidateReader.ListAsync(ct))
            .Where(c => !c.IsSubcontractor || (includeSubcontractors && currentUser.IsAdmin)).ToList();
        var logger = loggerFactory.CreateLogger("Trynet.Api.Matching.CandidateSkillResolution");

        var ranked = CandidateRanking.Rank(candidates, assignmentTerms, vocabulary, logger, events);
        var topRanked = ranked
            .Take(analysisOptions.Value.MaxCandidatesPerAnalysis)
            .ToList();

        if (topRanked.Count == 0)
        {

            return Results.Ok(new AssignmentAiAnalysisDto(
                Assessable: true, NotAssessableReason: null, IsFake: aiClientKind == ResolvedAiClientKind.Fake,
                ModelId: null, PromptVersion: null, Basis: null, ListingGaps: [],
                AbstainAll: true, AbstainReason: "Inga kandidater tillgängliga att bedöma.", Candidates: [],
                AnalyzedCandidateCount: 0, RankedCandidateCount: 0));
        }

        var nameByCandidateId = topRanked.ToDictionary(r => r.Candidate.Id, r => (r.Candidate.IsSubcontractor ? "(UK) " : "") + r.Candidate.Name);
        CandidateMaskingResult maskingResult;
        MatchVerdict verdict;
        string fingerprint;
        try
        {

            maskingResult = masker.Mask(topRanked.Select(r => r.Candidate).ToList());
            fingerprint = AiAnalysisFingerprint.Compute(aiIdentity, assignment, maskingResult.Candidates);

            var latest = await db.AiAnalyses.AsNoTracking().Include(a => a.Candidates)

                .Where(a => a.AssignmentId == id && a.SubjectConsultantId == null
                    && a.IncludesSubcontractors == includeSubcontractors && a.InputFingerprint == fingerprint)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync(ct);
            if (latest is not null && latest.InputFingerprint == fingerprint)
            {
                return Results.Ok(await FromSavedAsync(latest, nameByCandidateId, ct));
            }

            verdict = await aiClient.EvaluateAsync(assignment, maskingResult.Candidates, ct);
        }
        catch (Exception ex) when (ex is AiClientException or AiResponseInvalidException or CandidateMaskingTimeoutException)
        {

            await loggerFactory.CreateLogger("Trynet.Api.Api.AssignmentAiAnalysisHandler").LogEventAsync(events,
                new TrynetEvent(TrynetEventCodes.AiAnalysisFailed) { AssignmentId = id, Function = TrynetEventFunctions.Match }.From(ex), ex,
                "AI-analysen misslyckades för uppdrag {AssignmentId}, HTTP-status {HttpStatus}", id, HttpFailure.StatusOf(ex));
            return Results.Problem("AI-analysen misslyckades. Försök igen om en stund.", statusCode: 502);
        }

        var keywordScoreByCandidateId = topRanked.ToDictionary(r => r.Candidate.Id, r => r.Score.Total);

        var candidateResults = new List<AiAnalysisCandidateDto>(verdict.Candidates.Count);
        foreach (var candidateVerdict in verdict.Candidates)
        {

            if (!maskingResult.TryResolveCandidateId(candidateVerdict.Alias, out var candidateId)
                || !nameByCandidateId.TryGetValue(candidateId, out var name))
            {
                await loggerFactory.CreateLogger("Trynet.Api.Api.AssignmentAiAnalysisHandler").LogEventAsync(events,
                    new TrynetEvent(TrynetEventCodes.AiAnalysisUnknownCandidate) { AssignmentId = id }, null,
                    "AI-svaret innehöll ett id som inte gick att slå upp för uppdrag {AssignmentId}", id);
                return Results.Problem("AI-analysen misslyckades. Försök igen om en stund.", statusCode: 502);
            }

            candidateResults.Add(new AiAnalysisCandidateDto(
                candidateId,
                name,
                keywordScoreByCandidateId[candidateId],
                candidateVerdict.Recommendation,
                candidateVerdict.Rationale,
                candidateVerdict.SupportingSkills,
                candidateVerdict.Gaps));
        }

        var now = timeProvider.GetUtcNow();
        var dto = new AssignmentAiAnalysisDto(
            Assessable: true,
            NotAssessableReason: null,
            IsFake: aiClientKind == ResolvedAiClientKind.Fake,
            ModelId: verdict.Stamp.ModelId.ToString(),
            PromptVersion: verdict.Stamp.PromptVersion,
            Basis: verdict.Basis,
            ListingGaps: verdict.ListingGaps,
            AbstainAll: verdict.AbstainAll,
            AbstainReason: verdict.AbstainReason,
            Candidates: candidateResults,
            AnalyzedCandidateCount: topRanked.Count,
            RankedCandidateCount: ranked.Count,
            CreatedAt: now);

        return Results.Ok(dto with { AnalysisId = await TrySaveAsync(id, dto, fingerprint, now, ct, includeSubcontractors) });
    }

    private async Task<AssignmentAiAnalysisDto> FromSavedAsync(
        AiAnalysisEntity saved, IReadOnlyDictionary<string, string> nameByCandidateId, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var myRatings = await db.AiCandidateRatings.AsNoTracking()
            .Where(r => r.AnalysisId == saved.Id && r.UserId == userId)
            .ToDictionaryAsync(r => r.ConsultantId, r => r.Rating, ct);

        return new AssignmentAiAnalysisDto(
            Assessable: true,
            NotAssessableReason: null,
            IsFake: saved.IsFake,
            ModelId: saved.ModelId,
            PromptVersion: saved.PromptVersion,
            Basis: saved.ListingBasis,
            ListingGaps: saved.ListingGaps,
            AbstainAll: saved.AbstainAll,
            AbstainReason: saved.AbstainReason,
            Candidates: saved.Candidates.OrderBy(c => c.Position).Select(c => new AiAnalysisCandidateDto(
                c.ConsultantId,
                nameByCandidateId.GetValueOrDefault(c.ConsultantId, c.ConsultantId),
                c.KeywordScore,
                c.Recommendation,
                c.Rationale,
                c.SupportingSkills,
                c.Gaps,
                myRatings.TryGetValue(c.ConsultantId, out var rating) ? AiAnalysisFeedbackHandler.FormatRating(rating) : null)).ToList(),
            AnalyzedCandidateCount: saved.AnalyzedCandidateCount,
            RankedCandidateCount: saved.RankedCandidateCount,
            AnalysisId: saved.Id,
            CreatedAt: saved.CreatedAt,
            Reused: true);
    }

    private async Task<Guid?> TrySaveAsync(Guid assignmentId, AssignmentAiAnalysisDto dto, string fingerprint, DateTimeOffset now, CancellationToken ct, bool includeSubcontractors)
    {
        var analysis = new AiAnalysisEntity
        {
            Id = Guid.NewGuid(),
            AssignmentId = assignmentId,
            CreatedAt = now,
            RequestedBy = currentUser.UserId,
            ModelId = dto.ModelId!,
            PromptVersion = dto.PromptVersion!,
            IsFake = dto.IsFake,
            IncludesSubcontractors = includeSubcontractors,
            ListingBasis = dto.Basis!.Value,
            ListingGaps = [.. dto.ListingGaps],
            AbstainAll = dto.AbstainAll,
            AbstainReason = dto.AbstainReason,
            AnalyzedCandidateCount = dto.AnalyzedCandidateCount,
            RankedCandidateCount = dto.RankedCandidateCount,
            InputFingerprint = fingerprint,
            Candidates = dto.Candidates.Select((c, index) => new AiAnalysisCandidateEntity
            {
                ConsultantId = c.CandidateId,
                Position = index,
                KeywordScore = c.KeywordScore,
                Recommendation = c.Recommendation,
                Rationale = c.Rationale,
                SupportingSkills = [.. c.SupportingSkills],
                Gaps = [.. c.Gaps],
            }).ToList(),
        };
        db.AiAnalyses.Add(analysis);
        try
        {
            await db.SaveChangesAsync(ct);
            return analysis.Id;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {

            db.ChangeTracker.Clear();
            await loggerFactory.CreateLogger("Trynet.Api.Api.AssignmentAiAnalysisHandler").LogEventAsync(events,
                new TrynetEvent(TrynetEventCodes.AiAnalysisNotSaved) { AssignmentId = assignmentId, Reason = ex.GetType().Name }, null,
                "AI-analysen för uppdrag {AssignmentId} kunde inte sparas ({ErrorType})", assignmentId, ex.GetType().Name);
            return null;
        }
    }

    private AssignmentAiAnalysisDto NotAssessable(string reason) => new(
        Assessable: false, NotAssessableReason: reason, IsFake: aiClientKind == ResolvedAiClientKind.Fake,
        ModelId: null, PromptVersion: null, Basis: null, ListingGaps: [],
        AbstainAll: false, AbstainReason: null, Candidates: [],
        AnalyzedCandidateCount: 0, RankedCandidateCount: 0);
}
