namespace Trynet.Api.Ai;

public static class MatchVerdictValidator
{
    private const int MaxRationaleLength = 600;

    public static void Validate(MatchVerdict verdict, IReadOnlyList<string> expectedAliases)
    {
        var expected = new HashSet<string>(expectedAliases, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var candidate in verdict.Candidates)
        {
            if (!seen.Add(candidate.Alias))
            {
                throw new AiResponseInvalidException(AiResponseInvalidReason.DuplicateAlias);
            }

            if (candidate.Rationale.Length > MaxRationaleLength)
            {
                throw new AiResponseInvalidException(AiResponseInvalidReason.RationaleTooLong);
            }
        }

        if (seen.Except(expected).Any())
        {
            throw new AiResponseInvalidException(AiResponseInvalidReason.UnknownAlias);
        }

        if (expected.Except(seen).Any())
        {
            throw new AiResponseInvalidException(AiResponseInvalidReason.MissingAlias);
        }

        if (verdict.AbstainAll)
        {
            if (verdict.Candidates.Any(c => c.Recommendation != Recommendation.Abstain))
            {
                throw new AiResponseInvalidException(
                    AiResponseInvalidReason.AbstainAllInconsistentWithCandidates);
            }

            if (string.IsNullOrWhiteSpace(verdict.AbstainReason))
            {
                throw new AiResponseInvalidException(AiResponseInvalidReason.AbstainReasonMissing);
            }
        }
        else if (verdict.AbstainReason is not null)
        {
            throw new AiResponseInvalidException(
                AiResponseInvalidReason.AbstainReasonPresentWhenNotAbstaining);
        }

        if (verdict.Basis == ListingBasis.Insufficient && !verdict.AbstainAll)
        {
            throw new AiResponseInvalidException(
                AiResponseInvalidReason.InsufficientBasisWithoutAbstainAll);
        }

        if (verdict.Basis == ListingBasis.Thin
            && verdict.Candidates.Any(c => c.Recommendation == Recommendation.Recommended))
        {
            throw new AiResponseInvalidException(AiResponseInvalidReason.ThinBasisWithRecommendation);
        }
    }
}
