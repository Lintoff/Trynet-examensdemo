namespace Trynet.Api.Events;

public static class TrynetLog
{
    public static Task LogEventAsync(this ILogger logger, TrynetEventRecorder? events, TrynetEvent e, Exception? exception,
        string message, params object?[] args)
    {
        Log(logger, e, exception, message, args);
        return events?.RecordAsync(e) ?? Task.CompletedTask;
    }

    public static void LogEvent(this ILogger logger, TrynetEventRecorder? events, TrynetEvent e, Exception? exception,
        string message, params object?[] args)
    {
        Log(logger, e, exception, message, args);
        events?.RecordInBackground(e);
    }

    private static void Log(ILogger logger, TrynetEvent e, Exception? exception, string message, object?[] args)
    {
        var level = TrynetEventCodes.Definitions.TryGetValue(e.Code, out var definition) ? definition.Level : LogLevel.Error;
#pragma warning disable CA2254 // Mallen kommer från anroparen, som skriver den som en fast text.
        logger.Log(level, exception, message, args);
#pragma warning restore CA2254
    }
}
