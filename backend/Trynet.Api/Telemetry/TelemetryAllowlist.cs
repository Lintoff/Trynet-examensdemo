using System.Collections.Frozen;

namespace Trynet.Api.Telemetry;

public static class TelemetryAllowlist
{

    public static readonly FrozenSet<string> SpanAttributes = new[]
    {

        "http.request.method",
        "http.response.status_code",
        "http.route",
        "url.scheme",
        "url.full",
        "server.address",
        "server.port",
        "network.protocol.version",

        "error.type",

        "db.system",
        "db.system.name",
        "db.namespace",
        "db.operation.name",

        TrynetTelemetry.Attributes.Source,
        TrynetTelemetry.Attributes.Outcome,
        TrynetTelemetry.Attributes.Count,
        TrynetTelemetry.Attributes.PromptVersion,
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> MetricAttributes = new[]
    {
        "http.request.method",
        "http.response.status_code",
        "http.route",
        "url.scheme",
        "server.address",
        "network.protocol.version",
        "error.type",
        "aspnetcore.diagnostics.exception.result",
        "db.system",
        "db.system.name",
        "db.operation.name",
        "db.client.connection.state",
        "gc.heap.generation",
        "dotnet.gc.heap.generation",
        "cpu.mode",
        TrynetTelemetry.Attributes.Source,
        TrynetTelemetry.Attributes.Outcome,
        TrynetTelemetry.Attributes.PromptVersion,
        TrynetTelemetry.Attributes.TokenType,

        TrynetTelemetry.Attributes.Step,
        TrynetTelemetry.Attributes.Period,
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> LogAttributes = new[]
    {
        "AssignmentId", "CandidateCount", "ModelId", "PromptVersion", "InputTokens", "OutputTokens",
        "ReasoningTokens", "ElapsedMilliseconds", "ErrorType", "ExceptionType", "RunDate", "Profiles", "New",
        "Existing", "Failures", "Notices", "Read", "Amounts", "NoAmounts", "NoPrices", "Unclear", "Remaining",
        "Stopped", "TermCount", "NewTermCount", "WorkCount", "UncertainCount", "VersionId", "Count", "Reason",
        "HttpStatus", "Interpreted", "NotInterpreted", "AlreadyImported", "Created", "Updated", "LocationCount",
        "RoleCount", "Source", "Time", "Host", "Error", "Status", "MediaType", "MaxBytes", "PostId",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> SpanEventAttributes = FrozenSet<string>.Empty;
}
