namespace Trynet.Api.Ai;

public sealed record MatchVerdict(
    ListingBasis Basis,
    IReadOnlyList<string> ListingGaps,
    bool AbstainAll,
    string? AbstainReason,
    IReadOnlyList<CandidateVerdict> Candidates,
    AiResponseStamp Stamp);
