using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Trynet.Api.Data;
using Trynet.Api.Sync;
using Trynet.Api.Events;

namespace Trynet.Api.Sources;

public sealed class AssignmentFetchFailureTracker(
    IAlertSink alertSink,
    LocalAlertSink localAlertSink,
    IOptions<AssignmentFetchOptions> options,
    ILogger<AssignmentFetchFailureTracker> logger,
    TimeProvider timeProvider,
    TrynetEventRecorder? events = null)
{
    private readonly ConcurrentDictionary<AssignmentSource, int> _consecutiveFailures = new();

    public static string AlertSourceFor(AssignmentSource source) => $"AssignmentFetch.{source}";

    public async Task RecordFailureAsync(AssignmentSource source, string reason, CancellationToken ct)
    {
        var count = _consecutiveFailures.AddOrUpdate(source, 1, (_, c) => c + 1);

        logger.LogInformation(
            "Källan {Source} misslyckades ({Reason}), {Count} gånger i följd (kl {Time:u}).",
            source, reason, count, timeProvider.GetUtcNow());

        if (count == options.Value.FailureAlertThreshold)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.SourceFailedRepeatedly)
                { Source = source.ToString(), Reason = reason, Number = count }, null,
                "Källan {Source} har misslyckats {Count} gånger i följd ({Reason}).", source, count, reason);
            await alertSink.RaiseAsync(
                AlertSourceFor(source),
                $"Hämtning av uppdrag från {source} har misslyckats {count} gånger i följd ({reason}).",
                ct);
        }
    }

    public void MarkSuccess(AssignmentSource source)
    {
        _consecutiveFailures.TryRemove(source, out _);
        localAlertSink.Clear(AlertSourceFor(source));
    }
}
