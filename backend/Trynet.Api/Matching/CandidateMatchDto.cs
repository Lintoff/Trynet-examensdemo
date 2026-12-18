using System.Text.Json.Serialization;

namespace Trynet.Api.Matching;

public sealed record CandidateMatchDto(
    string CandidateId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CandidateName,
    int Score,
    IReadOnlyList<MatchExplanationLine> Breakdown);
