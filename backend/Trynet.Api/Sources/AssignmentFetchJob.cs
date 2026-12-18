using System.Diagnostics;
using Trynet.Api.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trynet.Api.Data;
using Trynet.Api.Events;

namespace Trynet.Api.Sources;

public sealed class AssignmentFetchJob(
    IEnumerable<IAssignmentFetcher> fetchers,
    IServiceScopeFactory scopeFactory,
    AssignmentFetchLocks locks,
    AssignmentFetchFailureTracker failureTracker,
    IOptions<AssignmentFetchOptions> options,
    ILogger<AssignmentFetchJob> logger,
    TimeProvider timeProvider,
    TrynetEventRecorder? events = null)
{

    public async Task RunAllAsync(bool isFirstRunAfterStartup, CancellationToken ct)
    {
        foreach (var fetcher in fetchers)
        {
            await RunOneAsync(fetcher, isFirstRunAfterStartup, ct);
        }
    }

    private async Task RunOneAsync(IAssignmentFetcher fetcher, bool isFirstRunAfterStartup, CancellationToken ct)
    {
        var source = fetcher.Source;
        var semaphore = locks.GetLock(source);
        using var activity = TrynetTelemetry.ActivitySource.StartActivity("assignment-fetch source");
        activity?.SetTag(TrynetTelemetry.Attributes.Source, source.ToString());

        if (!await semaphore.WaitAsync(0, ct))
        {
            logger.LogInformation(
                "Hoppar över {Source}: en hämtning (manuell eller schemalagd) pågår redan.", source);
            RecordFetch(activity, source, "hoppade_over");
            return;
        }

        try
        {

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrynetDbContext>();

            if (isFirstRunAfterStartup && await WasFetchedRecentlyAsync(db, source, ct))
            {
                logger.LogInformation(
                    "Hoppar över {Source} vid uppstart: hämtades nyligen (inom intervallet).", source);
                RecordFetch(activity, source, "hoppade_over");
                return;
            }

            var ingest = scope.ServiceProvider.GetRequiredService<AssignmentIngestService>();
            var fetched = await fetcher.FetchAsync(ct);
            await ingest.IngestAsync(source, fetched, ct);
            TrynetTelemetry.FetchedAssignments.Add(fetched.Count,
                new KeyValuePair<string, object?>(TrynetTelemetry.Attributes.Source, source.ToString()));
            activity?.SetTag(TrynetTelemetry.Attributes.Count, fetched.Count);

            if (fetched.Count == 0)
            {
                RecordFetch(activity, source, "noll_traffar");
                await failureTracker.RecordFailureAsync(source, "NollTraffar", ct);
            }
            else
            {
                RecordFetch(activity, source, "ok");
                failureTracker.MarkSuccess(source);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.SourceFetchFailed) { Source = source.ToString() }.From(ex), ex,
                "Hämtning från {Source} misslyckades, HTTP-status {HttpStatus}.", source, HttpFailure.StatusOf(ex));
            RecordFetch(activity, source, "fel");
            activity?.SetStatus(ActivityStatusCode.Error);
            await failureTracker.RecordFailureAsync(source, HttpFailure.ReasonOf(ex), ct);
        }
        finally
        {
            semaphore.Release();
        }
    }

    private static void RecordFetch(Activity? activity, AssignmentSource source, string outcome)
    {
        activity?.SetTag(TrynetTelemetry.Attributes.Outcome, outcome);
        TrynetTelemetry.FetchRuns.Add(1,
            new KeyValuePair<string, object?>(TrynetTelemetry.Attributes.Source, source.ToString()),
            new KeyValuePair<string, object?>(TrynetTelemetry.Attributes.Outcome, outcome));
    }

    private async Task<bool> WasFetchedRecentlyAsync(TrynetDbContext db, AssignmentSource source, CancellationToken ct)
    {
        var lastSeenAt = await db.Assignments
            .Where(a => a.Source == source)
            .OrderByDescending(a => a.LastSeenAt)
            .Select(a => (DateTimeOffset?)a.LastSeenAt)
            .FirstOrDefaultAsync(ct);

        return lastSeenAt is not null && timeProvider.GetUtcNow() - lastSeenAt.Value < options.Value.Interval;
    }
}
