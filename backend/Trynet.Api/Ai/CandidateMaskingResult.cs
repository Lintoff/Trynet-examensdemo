namespace Trynet.Api.Ai;

public sealed class CandidateMaskingResult
{
    private readonly IReadOnlyDictionary<string, string> _aliasToCandidateId;

    public CandidateMaskingResult(
        IReadOnlyList<MaskedCandidate> candidates, IReadOnlyDictionary<string, string> aliasToCandidateId)
    {
        Candidates = candidates;
        _aliasToCandidateId = aliasToCandidateId;
    }

    public IReadOnlyList<MaskedCandidate> Candidates { get; }

    public bool TryResolveCandidateId(string alias, out string candidateId)
    {
        if (_aliasToCandidateId.TryGetValue(alias, out var found))
        {
            candidateId = found;
            return true;
        }

        candidateId = string.Empty;
        return false;
    }
}
