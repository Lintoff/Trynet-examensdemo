using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trynet.Api.Ai;

public static class MatchResponseParser
{
    public static MatchVerdict Parse(string responseJson, IReadOnlyList<string> expectedAliases, AiResponseStamp stamp)
    {
        ResponseModel? model;
        try
        {
            model = JsonSerializer.Deserialize<ResponseModel>(responseJson);
        }
        catch (JsonException)
        {
            throw new AiResponseInvalidException(AiResponseInvalidReason.Malformed);
        }

        if (model is null || model.Basis is null || model.ListingGaps is null || model.Candidates is null)
        {
            throw new AiResponseInvalidException(AiResponseInvalidReason.Malformed);
        }

        var candidates = model.Candidates
            .Select(c =>
            {

                var alias = c.Alias ?? c.Id;
                if (alias is null || c.Recommendation is null || c.Rationale is null
                    || c.SupportingSkills is null || c.Gaps is null)
                {
                    throw new AiResponseInvalidException(AiResponseInvalidReason.Malformed);
                }

                return new CandidateVerdict(
                    alias, ParseRecommendation(c.Recommendation), c.Rationale, c.SupportingSkills, c.Gaps);
            })
            .ToList();

        var verdict = new MatchVerdict(
            ParseBasis(model.Basis),
            model.ListingGaps,
            model.AbstainAll,
            model.AbstainReason,
            candidates,
            stamp);

        MatchVerdictValidator.Validate(verdict, expectedAliases);

        return verdict;
    }

    private static ListingBasis ParseBasis(string value) => value switch
    {
        "tillrackligt" => ListingBasis.Sufficient,
        "tunt" => ListingBasis.Thin,
        "otillrackligt" => ListingBasis.Insufficient,
        _ => throw new AiResponseInvalidException(AiResponseInvalidReason.Malformed),
    };

    private static Recommendation ParseRecommendation(string value) => value switch
    {
        "rekommenderas" => Recommendation.Recommended,
        "mojlig" => Recommendation.Possible,
        "avstar" => Recommendation.Abstain,
        _ => throw new AiResponseInvalidException(AiResponseInvalidReason.Malformed),
    };

    private sealed record CandidateResponseModel(
        [property: JsonPropertyName("alias")] string? Alias,
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("recommendation")] string? Recommendation,
        [property: JsonPropertyName("rationale")] string? Rationale,
        [property: JsonPropertyName("supporting_skills")] List<string>? SupportingSkills,
        [property: JsonPropertyName("gaps")] List<string>? Gaps);

    private sealed record ResponseModel(
        [property: JsonPropertyName("basis")] string? Basis,
        [property: JsonPropertyName("listing_gaps")] List<string>? ListingGaps,
        [property: JsonPropertyName("abstain_all")] bool AbstainAll,
        [property: JsonPropertyName("abstain_reason")] string? AbstainReason,
        [property: JsonPropertyName("candidates")] List<CandidateResponseModel>? Candidates);
}
