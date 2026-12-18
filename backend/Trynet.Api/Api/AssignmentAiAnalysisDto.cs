using Trynet.Api.Ai;

namespace Trynet.Api.Api;

public sealed record AssignmentAiAnalysisDto(
    bool Assessable,
    string? NotAssessableReason,
    bool IsFake,
    string? ModelId,
    string? PromptVersion,
    ListingBasis? Basis,
    IReadOnlyList<string> ListingGaps,
    bool AbstainAll,
    string? AbstainReason,
    IReadOnlyList<AiAnalysisCandidateDto> Candidates,
    int AnalyzedCandidateCount,
    int RankedCandidateCount,
    Guid? AnalysisId = null,
    DateTimeOffset? CreatedAt = null,
    bool Reused = false);

public sealed record AiAnalysisCandidateDto(
    string CandidateId,
    string CandidateName,
    int KeywordScore,
    Recommendation Recommendation,
    string Rationale,
    IReadOnlyList<string> SupportingSkills,
    IReadOnlyList<string> Gaps,
    string? MyRating = null);
