using Trynet.Api.Candidates;

namespace Trynet.Api.Ai;

public interface ICandidateMasker
{
    CandidateMaskingResult Mask(IReadOnlyList<Candidate> candidates);
}
