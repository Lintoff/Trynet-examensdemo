using System.Collections.Concurrent;

namespace Trynet.Api.Sync;

public sealed class LocalAlertSink(ILogger<LocalAlertSink> logger) : IAlertSink
{
    private readonly ConcurrentDictionary<string, string> _activeAlertsBySource = new();

    public Task RaiseAsync(string source, string message, CancellationToken ct)
    {
        _activeAlertsBySource[source] = message;

        logger.LogInformation("Larm från {Source}: {Message}", source, message);
        return Task.CompletedTask;
    }

    public void Clear(string source) => _activeAlertsBySource.TryRemove(source, out _);

    public bool HasActiveAlerts => !_activeAlertsBySource.IsEmpty;

    public IReadOnlyDictionary<string, string> ActiveAlerts =>
        new Dictionary<string, string>(_activeAlertsBySource);
}
