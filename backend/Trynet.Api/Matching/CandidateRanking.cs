using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Events;

namespace Trynet.Api.Matching;

public static class CandidateRanking
{
    public sealed record RankedCandidate(Candidate Candidate, MatchScore Score);

    public static IReadOnlyList<RankedCandidate> Rank(
        IReadOnlyList<Candidate> candidates,
        IReadOnlyList<string> assignmentTerms,
        ICompetenceVocabulary vocabulary,
        ILogger logger,
        TrynetEventRecorder? events = null) =>
        candidates
            .Select(c => new RankedCandidate(
                c, CandidateMatcher.Score(c.ToMatchable(vocabulary, logger, events), assignmentTerms)))
            .OrderByDescending(r => r.Score.Total)

            .ThenBy(r => r.Candidate.Id.Length)
            .ThenBy(r => r.Candidate.Id, StringComparer.Ordinal)
            .ToList();
}
