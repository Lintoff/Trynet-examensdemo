using Microsoft.EntityFrameworkCore;
using Trynet.Api.Candidates;
using Trynet.Api.Data;
using Trynet.Api.Events;

namespace Trynet.Api.Ai;

public sealed record IndividualAnalysisOutcome(AiAnalysisEntity Analysis, bool Reused, bool Saved, AiTokenUsage? Usage);

public sealed class IndividualAiAnalysisService(
    TrynetDbContext db,
    ICandidateMasker masker,
    IAiClient aiClient,
    ResolvedAiClientKind aiClientKind,
    AiAnalysisIdentity aiIdentity,
    TimeProvider timeProvider,
    ILogger<IndividualAiAnalysisService> logger,
    TrynetEventRecorder? events = null)
{

    public async Task<IReadOnlyDictionary<Guid, AiAnalysisEntity>> FindCurrentAsync(
        Candidate candidate, IReadOnlyList<Assignment> assignments, CancellationToken ct)
    {
        if (assignments.Count == 0) return new Dictionary<Guid, AiAnalysisEntity>();

        var masked = masker.Mask([candidate]).Candidates;
        var fingerprints = assignments.ToDictionary(a => a.Id, a => AiAnalysisFingerprint.Compute(aiIdentity, a, masked));
        var ids = fingerprints.Keys.ToList();
        var saved = await db.AiAnalyses.AsNoTracking().Include(a => a.Candidates)
            .Where(a => a.SubjectConsultantId == candidate.Id && ids.Contains(a.AssignmentId))
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);
        return saved
            .Where(a => a.InputFingerprint == fingerprints[a.AssignmentId])
            .GroupBy(a => a.AssignmentId)
            .ToDictionary(g => g.Key, g => g.First());
    }

    public async Task<IndividualAnalysisOutcome> RunAsync(
        Candidate candidate, Assignment assignment, int matchCount, string requestedBy, CancellationToken ct)
    {
        var masking = masker.Mask([candidate]);
        var fingerprint = AiAnalysisFingerprint.Compute(aiIdentity, assignment, masking.Candidates);

        var current = await db.AiAnalyses.AsNoTracking().Include(a => a.Candidates)
            .Where(a => a.AssignmentId == assignment.Id && a.SubjectConsultantId == candidate.Id && a.InputFingerprint == fingerprint)
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (current is not null) return new IndividualAnalysisOutcome(current, Reused: true, Saved: true, Usage: null);

        var verdict = await aiClient.EvaluateAsync(assignment, masking.Candidates, ct);

        if (verdict.Candidates.Any(c => !masking.TryResolveCandidateId(c.Alias, out var id) || id != candidate.Id))
            throw new AiClientException("AI-svaret gällde en annan kandidat än den som skickades.");

        var analysis = new AiAnalysisEntity
        {
            Id = Guid.NewGuid(),
            AssignmentId = assignment.Id,
            CreatedAt = timeProvider.GetUtcNow(),
            RequestedBy = requestedBy,
            ModelId = verdict.Stamp.ModelId.ToString(),
            PromptVersion = verdict.Stamp.PromptVersion,
            IsFake = aiClientKind == ResolvedAiClientKind.Fake,
            IncludesSubcontractors = candidate.IsSubcontractor,
            SubjectConsultantId = candidate.Id,
            ListingBasis = verdict.Basis,
            ListingGaps = [.. verdict.ListingGaps],
            AbstainAll = verdict.AbstainAll,
            AbstainReason = verdict.AbstainReason,
            AnalyzedCandidateCount = 1,
            RankedCandidateCount = 1,
            InputFingerprint = fingerprint,
            Candidates = verdict.Candidates.Select((c, index) => new AiAnalysisCandidateEntity
            {
                ConsultantId = candidate.Id,
                Position = index,
                KeywordScore = matchCount,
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
            return new IndividualAnalysisOutcome(analysis, Reused: false, Saved: true, verdict.Stamp.Usage);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {

            db.ChangeTracker.Clear();
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.AiAnalysisNotSaved)
                { AssignmentId = assignment.Id, ConsultantId = candidate.Id, Function = TrynetEventFunctions.Individual, Reason = ex.GetType().Name }, null,
                "Den enskilda AI-analysen för uppdrag {AssignmentId} kunde inte sparas ({ErrorType})", assignment.Id, ex.GetType().Name);
            return new IndividualAnalysisOutcome(analysis, Reused: false, Saved: false, verdict.Stamp.Usage);
        }
    }
}
