using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Trynet.Api.Telemetry;

public sealed partial class LogScrubber : BaseProcessor<LogRecord>
{
    public const string OriginalFormat = "{OriginalFormat}";

    public override void OnEnd(LogRecord record)
    {
        var own = IsTrynetCategory(record.CategoryName);
        string? template = null;
        var kept = new List<KeyValuePair<string, object?>>();

        if (record.Attributes is not null)
        {
            foreach (var attribute in record.Attributes)
            {
                if (attribute.Key == OriginalFormat)
                {
                    template = attribute.Value as string;
                }
                else if (own && TelemetryAllowlist.LogAttributes.Contains(attribute.Key))
                {
                    kept.Add(new(attribute.Key, Simple(attribute.Value)));
                }
            }
        }

        if (record.Exception is { } exception)
        {
            kept.Add(new("exception.type", exception.GetType().FullName));
            if (exception.StackTrace is { } stackTrace) kept.Add(new("exception.stacktrace", WithoutPaths(stackTrace)));
            record.Exception = null;
        }

        record.Body = own ? template : record.EventId.Name;
        record.FormattedMessage = null;
        record.Attributes = kept;
    }

    internal static string WithoutPaths(string stackTrace) =>
        PathInStackFrame().Replace(stackTrace, " in $1:line");

    [System.Text.RegularExpressions.GeneratedRegex(@" in [^\r\n]*[\\/]([^\\/\r\n]+?):line")]
    private static partial System.Text.RegularExpressions.Regex PathInStackFrame();

    internal static bool IsTrynetCategory(string? category) =>
        category is not null && (category == "Trynet.Api" || category.StartsWith("Trynet.", StringComparison.Ordinal));

    private static object? Simple(object? value) => value switch
    {
        null => null,
        string or bool or int or long or double or decimal or float or short or byte => value,
        Guid or DateOnly or DateTime or DateTimeOffset or TimeSpan => value.ToString(),
        Enum e => e.ToString(),
        _ => value.GetType().Name,
    };
}
