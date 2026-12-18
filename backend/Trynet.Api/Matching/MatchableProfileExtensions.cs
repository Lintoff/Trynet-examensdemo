using Microsoft.Extensions.Logging;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Events;

namespace Trynet.Api.Matching;

public static class MatchableProfileExtensions
{

    public static MatchableProfile ToMatchable(
        this Candidate candidate, ICompetenceVocabulary vocabulary, ILogger logger, TrynetEventRecorder? events = null)
    {
        var resolved = new List<string>(candidate.Skills.Count);
        var unresolvedCount = 0;

        foreach (var rawSkill in candidate.Skills)
        {
            if (vocabulary.TryResolve(rawSkill, out var canonicalTerm))
            {
                resolved.Add(canonicalTerm);
            }
            else
            {
                unresolvedCount++;
            }
        }

        if (unresolvedCount > 0)
        {
            logger.LogEvent(events, new TrynetEvent(TrynetEventCodes.ProfileUnresolvedCompetences)
                { ConsultantId = candidate.Id, Number = unresolvedCount }, null,
                "{Count} rå kompetens(er) för konsult {ConsultantId} kunde inte mappas mot " +
                "den kontrollerade vokabulären och ingår inte i matchningen.",
                unresolvedCount, candidate.Id);
        }

        return new MatchableProfile(
            resolved.Distinct(StringComparer.Ordinal).ToList(), candidate.Location, candidate.LocationFlexible);
    }
}
