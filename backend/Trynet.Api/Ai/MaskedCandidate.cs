using System.Text;
using Trynet.Api.Candidates;

namespace Trynet.Api.Ai;

public sealed record MaskedCandidate(
    string Alias,
    string? MaskedProfile,
    string? MaskedCvText,
    IReadOnlyList<string> Skills,
    string? Location,
    bool LocationFlexible,
    IReadOnlyList<CandidateWorkExperience>? MaskedWorkExperiences = null,
    IReadOnlyList<string>? MaskedEducations = null,
    IReadOnlyList<string>? MaskedCertificates = null,
    string? Name = null)
{

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Alias = {Alias}, ");
        builder.Append($"Name = {DescribeText(Name)}, ");
        builder.Append($"MaskedProfile = {DescribeText(MaskedProfile)}, ");
        builder.Append($"MaskedCvText = {DescribeText(MaskedCvText)}, ");
        builder.Append($"Skills = [{string.Join(", ", Skills)}], ");
        builder.Append($"Location = {Location}, ");
        builder.Append($"LocationFlexible = {LocationFlexible}, ");
        builder.Append($"MaskedWorkExperiences = [{MaskedWorkExperiences?.Count ?? 0} rader], ");
        builder.Append($"MaskedEducations = [{MaskedEducations?.Count ?? 0} rader], ");
        builder.Append($"MaskedCertificates = [{MaskedCertificates?.Count ?? 0} rader]");
        return true;
    }

    private static string DescribeText(string? text) =>
        text is null ? "null" : $"[{text.Length} tecken]";
}
