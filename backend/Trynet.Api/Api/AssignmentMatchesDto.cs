using Trynet.Api.Matching;

namespace Trynet.Api.Api;

public sealed record AssignmentMatchesDto(
    bool Assessable,
    string? NotAssessableReason,
    IReadOnlyList<CandidateMatchDto> Candidates,
    int ZeroScoreCount);
