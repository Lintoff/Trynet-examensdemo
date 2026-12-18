using System.Diagnostics;
using System.Text.Json;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Trynet.Api.Telemetry;

public static class TelemetryRegistration
{
    public const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";
    public const string ServiceName = "trynet";

    public static bool AddTrynetTelemetry(WebApplicationBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(builder.Configuration[EndpointSetting])) return false;

        var version = ReadVersion(builder.Configuration, builder.Environment.ContentRootPath);
        var environment = builder.Environment.EnvironmentName;

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(ServiceName, serviceVersion: version, autoGenerateServiceInstanceId: false)
                .AddAttributes([new("deployment.environment.name", environment)]))
            .WithTracing(tracing => TelemetryPipeline.ConfigureTracing(tracing).AddOtlpExporter())
            .WithMetrics(metrics => TelemetryPipeline.ConfigureMetrics(metrics).AddOtlpExporter())
            .WithLogging(
                logging => logging.AddProcessor(new LogScrubber()).AddOtlpExporter(),
                TelemetryPipeline.ConfigureLogOptions);

        builder.Logging.AddFilter<OpenTelemetry.Logs.OpenTelemetryLoggerProvider>(null, LogLevel.Warning);
        builder.Logging.AddFilter<OpenTelemetry.Logs.OpenTelemetryLoggerProvider>("Trynet", LogLevel.Information);

        DistributedContextPropagator.Current = DistributedContextPropagator.CreateNoOutputPropagator();
        return true;
    }

    internal static string ReadVersion(IConfiguration configuration, string contentRootPath)
    {
        try
        {
            var path = Path.GetFullPath(Path.Combine(contentRootPath,
                configuration["Frontend:Path"] ?? "../../frontend", "version.json"));
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty("version", out var v) && v.GetString() is { Length: > 0 } s ? s : "okänd";
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException)
        {
            return "okänd";
        }
    }
}
