using Trynet.Api.Api;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Events;

namespace Trynet.Api.Sources;

public sealed class ManualAssignmentFetchHandler(
    IEnumerable<IAssignmentFetcher> fetchers,
    AssignmentIngestService ingest,
    AssignmentFetchLocks locks,
    AssignmentFetchFailureTracker failureTracker,
    ICurrentUser currentUser,
    ILogger<ManualAssignmentFetchHandler> logger,
    TrynetEventRecorder? events = null)
{
    public async Task<IResult> HandleAsync(AssignmentSource source, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var fetcher = fetchers.SingleOrDefault(f => f.Source == source);
        if (fetcher is null)
        {
            return Results.NotFound($"Ingen hämtare är byggd för källan {source} ännu.");
        }

        var semaphore = locks.GetLock(source);
        if (!await semaphore.WaitAsync(0, ct))
        {
            return Results.Conflict(
                $"En hämtning för {source} pågår redan (schemalagd eller manuell) — försök igen om en stund.");
        }

        try
        {
            var fetched = await fetcher.FetchAsync(ct);
            var result = await ingest.IngestAsync(source, fetched, ct);

            if (fetched.Count > 0)
            {
                failureTracker.MarkSuccess(source);
            }

            return Results.Ok(result);
        }
        catch (Exception ex)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.SourceManualFetchFailed) { Source = source.ToString() }.From(ex), ex,
                "Hämtning från {Source} misslyckades, HTTP-status {HttpStatus}", source, HttpFailure.StatusOf(ex));
            return Results.Problem($"Hämtning från {source} misslyckades", statusCode: 502);
        }
        finally
        {
            semaphore.Release();
        }
    }
}
