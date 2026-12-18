using Trynet.Api.Ai;

namespace Trynet.Api.Data;

public class AiAnalysisEntity
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public required string RequestedBy { get; set; }

    public required string ModelId { get; set; }
    public required string PromptVersion { get; set; }
    public bool IsFake { get; set; }
    public bool IncludesSubcontractors { get; set; }

    public string? SubjectConsultantId { get; set; }

    public ListingBasis ListingBasis { get; set; }
    public List<string> ListingGaps { get; set; } = [];
    public bool AbstainAll { get; set; }
    public string? AbstainReason { get; set; }
    public int AnalyzedCandidateCount { get; set; }
    public int RankedCandidateCount { get; set; }

    public string? InputFingerprint { get; set; }

    public List<AiAnalysisCandidateEntity> Candidates { get; set; } = [];
}

public class AiAnalysisCandidateEntity
{
    public Guid AnalysisId { get; set; }
    public required string ConsultantId { get; set; }

    public int Position { get; set; }

    public int KeywordScore { get; set; }
    public Recommendation Recommendation { get; set; }
    public required string Rationale { get; set; }
    public List<string> SupportingSkills { get; set; } = [];
    public List<string> Gaps { get; set; } = [];
}

public enum AiCandidateRating
{
    Up,
    Down,
}

public class AiCandidateRatingEntity
{
    public Guid AnalysisId { get; set; }
    public required string ConsultantId { get; set; }
    public required string UserId { get; set; }
    public AiCandidateRating Rating { get; set; }
    public DateTimeOffset RatedAt { get; set; }
}

public class AiAnalysisCommentEntity
{
    public const int TextMaxLength = 4000;

    public Guid Id { get; set; }
    public Guid AnalysisId { get; set; }
    public required string UserId { get; set; }
    public required string Text { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
