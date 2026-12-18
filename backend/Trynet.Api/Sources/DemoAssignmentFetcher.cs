using Trynet.Api.Data;
namespace Trynet.Api.Sources;
public sealed class DemoAssignmentFetcher : IAssignmentFetcher
{
    public AssignmentSource Source => AssignmentSource.DemoSourceA;
    public Task<IReadOnlyList<FetchedAssignment>> FetchAsync(CancellationToken ct)
    {
        IReadOnlyList<FetchedAssignment> result = [
            new("demo-01", "https://uppdrag.example.invalid/01", "Drifttekniker", "Exempelkund", "Drift av Linux, Docker och PostgreSQL i Azure.", "Lund", DateTimeOffset.UtcNow.Date, true),
            new("demo-02", "https://uppdrag.example.invalid/02", "Molnarkitekt", "Exempelkund", "Planera identitet med Azure och Entra ID.", "Distans", DateTimeOffset.UtcNow.Date, true)
        ];
        return Task.FromResult(result);
    }
}
