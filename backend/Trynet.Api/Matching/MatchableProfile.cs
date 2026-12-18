namespace Trynet.Api.Matching;

public sealed record MatchableProfile(
    IReadOnlyList<string> Skills,
    string? Location,
    bool LocationFlexible);
