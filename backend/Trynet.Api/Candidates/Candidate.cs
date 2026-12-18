using System.Text;

namespace Trynet.Api.Candidates;

public sealed record Candidate(
    string Id,
    string Name,
    string? Location,
    IReadOnlyList<string> Skills,
    string? Profile,
    string? Note,
    bool LocationFlexible,
    string? CvText,
    IReadOnlyList<CandidateWorkExperience>? WorkExperiences = null,
    IReadOnlyList<string>? Educations = null,
    IReadOnlyList<string>? Certificates = null,
    bool IsSubcontractor = false)
{

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Id = {Id}, Name = [redigerat], Location = {Location}, ");
        builder.Append($"Skills = [{string.Join(", ", Skills)}], Profile = {DescribeText(Profile)}, ");
        builder.Append("Note = [redigerat], ");
        builder.Append($"LocationFlexible = {LocationFlexible}, CvText = {DescribeText(CvText)}, ");

        builder.Append($"WorkExperiences = [{WorkExperiences?.Count ?? 0} rader], Educations = [{Educations?.Count ?? 0} rader], ");
        builder.Append($"Certificates = [{Certificates?.Count ?? 0} rader]");
        return true;
    }

    private static string DescribeText(string? text) =>
        text is null ? "null" : $"[{text.Length} tecken]";
}
