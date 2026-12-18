namespace Trynet.Api.Matching;

public sealed record MatchExplanationLine(string Description, int Points);

public sealed record MatchScore(int Total, IReadOnlyList<MatchExplanationLine> Breakdown);
