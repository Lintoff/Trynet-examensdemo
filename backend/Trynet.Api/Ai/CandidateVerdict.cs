using System.Text;

namespace Trynet.Api.Ai;

public sealed record CandidateVerdict(
    string Alias,
    Recommendation Recommendation,
    string Rationale,
    IReadOnlyList<string> SupportingSkills,
    IReadOnlyList<string> Gaps)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Alias = {Alias}, ");
        builder.Append($"Recommendation = {Recommendation}, ");
        builder.Append($"Rationale = [{Rationale.Length} tecken], ");
        builder.Append($"SupportingSkills = [{string.Join(", ", SupportingSkills)}], ");
        builder.Append($"Gaps = [{string.Join(", ", Gaps)}]");
        return true;
    }
}
