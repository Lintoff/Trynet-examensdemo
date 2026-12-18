using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Matching;
using Trynet.Api.Events;

namespace Trynet.Api.Ai;

public sealed record FunnelCount(string Step, string Period, string Source, long Count);

public sealed class AssignmentFunnel(
    TrynetDbContext db,
    AssignmentSnapshotCache snapshots,
    DatabaseRoleList roleLists,
    ICompetenceVocabulary vocabulary,
    IOptions<TopAnalysisJobOptions> options,
    TimeProvider timeProvider,
    ILoggerFactory loggerFactory,
    TrynetEventRecorder? events = null)
{

    public static readonly IReadOnlyList<string> Steps =
    [
        "1_hamtade", "2_relevanta", "3_bedombara", "4_minst_en_matchning", "5_starka",
        "6_ai_analyserade", "7_ai_rekommenderar", "8_haller_med", "9_favoriter",
    ];

    public static readonly IReadOnlyList<(string Name, int Days)> Periods = [("7d", 7), ("30d", 30)];

    public async Task<IReadOnlyList<FunnelCount>> CountAsync(IReadOnlyList<Candidate> activeCandidates, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        var longest = now.AddDays(-Periods.Max(p => p.Days));
        var snapshot = await snapshots.GetAsync(db, ct);
        var rolesById = snapshot.RolesFor(roleLists.Current);
        var logger = loggerFactory.CreateLogger("Trynet.Api.Matching.CandidateSkillResolution");
        var internalCandidates = activeCandidates.Where(c => !c.IsSubcontractor).ToList();
        var profiles = internalCandidates.Select(c => c.ToMatchable(vocabulary, logger, events)).ToList();
        var internalIds = internalCandidates.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var minimum = options.Value.MinMatchingCompetences;

        var items = snapshot.Items.Where(i => i.FirstSeenAt > longest && i.FirstSeenAt <= now).ToList();
        var reached = new Dictionary<Guid, int>();
        foreach (var item in items)
        {
            var step = 1;
            if (AssignmentRelevance.IsRelevant(rolesById[item.Dto.Id], item.Dto.MatchedTerms))
            {
                step = 2;
                if (item.CanAssess)
                {
                    step = 3;
                    var best = CandidateMatcher.BestMatch(profiles, item.Dto.MatchedTerms);
                    if (best >= 1) step = 4;
                    if (best >= minimum) step = 5;
                }
            }
            reached[item.Dto.Id] = step;
        }

        var strong = reached.Where(r => r.Value == 5).Select(r => r.Key).ToList();
        if (strong.Count > 0)
        {
            var internalIdList = internalIds.ToList();

            var analyses = await db.AiAnalyses.AsNoTracking()
                .Where(a => strong.Contains(a.AssignmentId) && !a.IsFake
                    && (a.SubjectConsultantId == null || internalIdList.Contains(a.SubjectConsultantId)))
                .Select(a => new { a.Id, a.AssignmentId })
                .ToListAsync(ct);
            var assignmentOf = analyses.ToDictionary(a => a.Id, a => a.AssignmentId);
            foreach (var analysis in analyses) reached[analysis.AssignmentId] = 6;

            var analysisIds = assignmentOf.Keys.ToList();
            var recommended = await db.AiAnalysisCandidates.AsNoTracking()
                .Where(c => analysisIds.Contains(c.AnalysisId) && internalIdList.Contains(c.ConsultantId)
                    && c.Recommendation == Recommendation.Recommended)
                .Select(c => new { c.AnalysisId, c.ConsultantId })
                .ToListAsync(ct);
            foreach (var row in recommended) reached[assignmentOf[row.AnalysisId]] = 7;

            var recommendedPairs = recommended.Select(r => (r.AnalysisId, r.ConsultantId)).ToHashSet();
            var recommendedAnalysisIds = recommended.Select(r => r.AnalysisId).Distinct().ToList();
            var thumbsUp = await db.AiCandidateRatings.AsNoTracking()
                .Where(r => recommendedAnalysisIds.Contains(r.AnalysisId) && r.Rating == AiCandidateRating.Up)
                .Select(r => new { r.AnalysisId, r.ConsultantId })
                .ToListAsync(ct);
            var agreed = thumbsUp.Where(r => recommendedPairs.Contains((r.AnalysisId, r.ConsultantId)))
                .Select(r => assignmentOf[r.AnalysisId]).ToHashSet();
            foreach (var assignmentId in agreed) reached[assignmentId] = 8;

            var agreedIds = agreed.ToList();
            var starred = await db.SavedAssignments.AsNoTracking()
                .Where(s => agreedIds.Contains(s.AssignmentId))
                .Select(s => s.AssignmentId)
                .Distinct()
                .ToListAsync(ct);
            foreach (var assignmentId in starred) reached[assignmentId] = 9;
        }

        var sources = items.Select(i => i.Dto.Source.ToString()).Distinct().Order(StringComparer.Ordinal).ToList();
        var counts = new List<FunnelCount>();
        foreach (var (period, days) in Periods)
        {
            var from = now.AddDays(-days);
            var inPeriod = items.Where(i => i.FirstSeenAt > from).ToList();
            foreach (var source in sources)
            {
                var steps = inPeriod.Where(i => i.Dto.Source.ToString() == source).Select(i => reached[i.Dto.Id]).ToList();
                for (var step = 1; step <= Steps.Count; step++)
                {
                    counts.Add(new FunnelCount(Steps[step - 1], period, source, steps.Count(s => s >= step)));
                }
            }
        }

        return counts;
    }
}
