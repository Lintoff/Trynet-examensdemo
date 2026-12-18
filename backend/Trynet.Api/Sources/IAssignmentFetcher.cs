using Trynet.Api.Data;

namespace Trynet.Api.Sources;

public interface IAssignmentFetcher
{
    AssignmentSource Source { get; }

    Task<IReadOnlyList<FetchedAssignment>> FetchAsync(CancellationToken ct);
}
