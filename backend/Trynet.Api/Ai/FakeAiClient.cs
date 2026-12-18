using System.Diagnostics;
using Trynet.Api.Data;

namespace Trynet.Api.Ai;

public sealed class FakeAiClient(
    ILogger<FakeAiClient> logger,
    Func<Assignment, IReadOnlyList<MaskedCandidate>, MatchVerdict>? recordedVerdict = null,
    Func<Assignment, IReadOnlyList<MaskedCandidate>, string>? recordedResponseJson = null) : IAiClient
{
    private static readonly ModelId FakeModelId = new("fejk", "inspelad-v1");
    private const string FakePromptVersion = "inspelad-v1";

    public Task<MatchVerdict> EvaluateAsync(
        Assignment assignment, IReadOnlyList<MaskedCandidate> candidates, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var expectedAliases = candidates.Select(c => c.Alias).ToList();

        MatchVerdict verdict;
        if (recordedResponseJson is not null)
        {
            var json = recordedResponseJson(assignment, candidates);
            verdict = MatchResponseParser.Parse(json, expectedAliases, FakeStamp());
        }
        else if (recordedVerdict is not null)
        {
            verdict = recordedVerdict(assignment, candidates);
            MatchVerdictValidator.Validate(verdict, expectedAliases);
        }
        else
        {
            verdict = BuildHeuristicVerdict(assignment, candidates);
            MatchVerdictValidator.Validate(verdict, expectedAliases);
        }

        AiCallLog.LogCall(logger, assignment.Id, candidates.Count, verdict.Stamp, stopwatch.ElapsedMilliseconds);

        return Task.FromResult(verdict);
    }

    private static AiResponseStamp FakeStamp() =>
        new(FakeModelId, FakePromptVersion, ReasoningEffort: null, new AiTokenUsage(0, 0));

    private static MatchVerdict BuildHeuristicVerdict(
        Assignment assignment, IReadOnlyList<MaskedCandidate> candidates)
    {
        var haystack = $"{assignment.Title} {assignment.Description}";
        var candidateVerdicts = candidates.Select(c => BuildCandidateVerdict(c, haystack)).ToList();
        var abstainAll = candidateVerdicts.Count == 0
            || candidateVerdicts.All(v => v.Recommendation == Recommendation.Abstain);

        return new MatchVerdict(
            Basis: ListingBasis.Sufficient,
            ListingGaps: [],
            AbstainAll: abstainAll,
            AbstainReason: abstainAll
                ? "Testsvar (fejkad klient): ingen kandidat träffade tillräckligt många kompetenser i annonstexten."
                : null,
            Candidates: candidateVerdicts,
            Stamp: FakeStamp());
    }

    private static CandidateVerdict BuildCandidateVerdict(MaskedCandidate candidate, string haystack)
    {
        var matchingSkills = candidate.Skills
            .Where(skill => haystack.Contains(skill, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var recommendation = matchingSkills.Count switch
        {
            >= 2 => Recommendation.Recommended,
            1 => Recommendation.Possible,
            _ => Recommendation.Abstain,
        };

        return new CandidateVerdict(
            Alias: candidate.Alias,
            Recommendation: recommendation,
            Rationale: $"Testsvar (fejkad klient): {matchingSkills.Count} av {candidate.Skills.Count} " +
                       "kompetenser träffade i annonstexten.",
            SupportingSkills: matchingSkills,
            Gaps: []);
    }
}
