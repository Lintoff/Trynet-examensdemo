using Trynet.Api.Data;

namespace Trynet.Api.Ai;

public interface IAiClient
{
    Task<MatchVerdict> EvaluateAsync(
        Assignment assignment, IReadOnlyList<MaskedCandidate> candidates, CancellationToken ct);
}
