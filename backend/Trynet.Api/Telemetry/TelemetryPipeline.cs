using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Trynet.Api.Telemetry;

public static class TelemetryPipeline
{

    internal static readonly double[] SecondsBoundaries = [0.01, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30, 120];

    internal static readonly string[] Meters =
    [
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Diagnostics",
        "System.Net.Http",
        "System.Runtime",
        "Npgsql",
        TrynetTelemetry.Name,
    ];

    public static TracerProviderBuilder ConfigureTracing(TracerProviderBuilder builder) => builder
        .SetSampler(new ParentBasedSampler(new DropRootClientSpansSampler()))
        .AddSource(TrynetTelemetry.Name)
        .AddSource("Npgsql")
        .AddAspNetCoreInstrumentation(options => options.Filter = IsTracedRequest)
        .AddHttpClientInstrumentation()
        .AddProcessor(new SpanScrubber());

    public static MeterProviderBuilder ConfigureMetrics(MeterProviderBuilder builder) => builder
        .AddMeter(Meters)
        .AddView(MetricView);

    public static void ConfigureLogOptions(OpenTelemetry.Logs.OpenTelemetryLoggerOptions options)
    {
        options.IncludeScopes = false;
        options.IncludeFormattedMessage = false;
        options.ParseStateValues = true;
    }

    internal static bool IsTracedRequest(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "/";
        if (path == "/" || path.Equals("/health", StringComparison.OrdinalIgnoreCase)) return false;
        if (path.StartsWith("/telemetry/", StringComparison.OrdinalIgnoreCase)) return false;
        return !Path.HasExtension(path);
    }

    internal static MetricStreamConfiguration MetricView(Instrument instrument)
    {
        var tagKeys = TelemetryAllowlist.MetricAttributes.ToArray();
        var isHistogram = instrument.GetType().IsGenericType
            && instrument.GetType().GetGenericTypeDefinition() == typeof(Histogram<>);
        if (isHistogram && instrument.Unit == "s")
        {
            return new ExplicitBucketHistogramConfiguration { Boundaries = SecondsBoundaries, TagKeys = tagKeys };
        }
        return new MetricStreamConfiguration { TagKeys = tagKeys };
    }

    internal sealed class DropRootClientSpansSampler : Sampler
    {
        public override SamplingResult ShouldSample(in SamplingParameters samplingParameters) =>
            samplingParameters.Kind == ActivityKind.Client
                ? new SamplingResult(SamplingDecision.Drop)
                : new SamplingResult(SamplingDecision.RecordAndSample);
    }
}
