namespace Trynet.Api.Ai;

public enum AiResponseInvalidReason
{

    Malformed,

    UnknownAlias,

    MissingAlias,

    DuplicateAlias,

    AbstainAllInconsistentWithCandidates,

    AbstainReasonMissing,

    AbstainReasonPresentWhenNotAbstaining,

    InsufficientBasisWithoutAbstainAll,

    ThinBasisWithRecommendation,

    RationaleTooLong,
}
