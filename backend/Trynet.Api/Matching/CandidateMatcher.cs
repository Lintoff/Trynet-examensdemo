using Trynet.Api.Data;

namespace Trynet.Api.Matching;

public static class CandidateMatcher
{

    public static bool CanAssess(Assignment assignment) => !string.IsNullOrWhiteSpace(assignment.Description);

    public static string NotAssessableReason(Assignment assignment) =>
        string.IsNullOrWhiteSpace(assignment.Url) ? NoDescription : AdIsAtSource;

    public const string NoDescription = "saknar beskrivning";

    public const string AdIsAtSource = "annonsen finns hos källan";

    public static MatchScore Score(MatchableProfile profile, IReadOnlyCollection<string> assignmentTerms)
    {

        var termSet = new HashSet<string>(assignmentTerms, StringComparer.Ordinal);

        var breakdown = new List<MatchExplanationLine>();
        foreach (var skill in profile.Skills)
        {
            if (termSet.Contains(skill))
            {
                breakdown.Add(new MatchExplanationLine(skill, 1));
            }
        }

        return new MatchScore(breakdown.Sum(l => l.Points), breakdown);
    }

    public static int BestMatch(IReadOnlyCollection<MatchableProfile> profiles, IReadOnlyCollection<string> assignmentTerms) =>
        profiles.Count > 0 ? profiles.Max(p => Score(p, assignmentTerms).Total) : 0;
}
