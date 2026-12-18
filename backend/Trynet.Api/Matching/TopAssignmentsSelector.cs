using Trynet.Api.Api;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Sources;
using Trynet.Api.Events;

namespace Trynet.Api.Matching;

public sealed record TopAssignment(AssignmentDto Assignment, DateTimeOffset Date, MatchScore Score);

public sealed class TopAssignmentsSelector(
    TrynetDbContext db,
    AssignmentSnapshotCache snapshots,
    AssignmentVisibility visibility,
    ICompetenceVocabulary vocabulary,
    TimeProvider timeProvider,
    ILoggerFactory loggerFactory,
    TrynetEventRecorder? events = null)
{
    public const int MaxAssignments = 10;

    public static readonly TimeSpan Period = TimeSpan.FromDays(30);

    public async Task<IReadOnlyList<TopAssignment>> SelectAsync(Candidate candidate, CancellationToken ct)
    {
        var isHidden = await visibility.LoadAsync(ct);
        var snapshot = await snapshots.GetAsync(db, ct);
        var earliest = timeProvider.GetUtcNow() - Period;
        var profile = candidate.ToMatchable(
            vocabulary, loggerFactory.CreateLogger("Trynet.Api.Matching.CandidateSkillResolution"), events);

        return snapshot.Items
            .Where(i => i.CanAssess && i.RadarDate >= earliest
                && !isHidden(i.Dto.Id, i.Dto.Source, i.Dto.LastSeenAt))
            .Select(i => new TopAssignment(i.Dto, i.RadarDate, CandidateMatcher.Score(profile, i.Dto.MatchedTerms)))
            .Where(t => t.Score.Total > 0)
            .OrderByDescending(t => t.Score.Total)
            .ThenByDescending(t => t.Date)
            .Take(MaxAssignments)
            .ToList();
    }
}
