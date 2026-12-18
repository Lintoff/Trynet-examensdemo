using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Trynet.Api.Telemetry;

public static class TrynetTelemetry
{
    public const string Name = "Trynet";

    public static readonly ActivitySource ActivitySource = new(Name);

    public static readonly Meter Meter = new(Name);

    public static readonly Counter<long> FetchRuns = Meter.CreateCounter<long>(
        "trynet.fetch.runs", "{run}", "Hämtningar per källa och utfall.");

    public static readonly Counter<long> FetchedAssignments = Meter.CreateCounter<long>(
        "trynet.fetch.assignments", "{assignment}", "Uppdrag som hämtades, per källa.");

    public static readonly Counter<long> AiTokens = Meter.CreateCounter<long>(
        "trynet.ai.tokens", "{token}", "AI-token per promptversion.");

    public static readonly Counter<long> MailMessages = Meter.CreateCounter<long>(
        "trynet.mail.messages", "{message}", "Mejl som lästes in, per utfall.");

    public static readonly Counter<long> PricesRead = Meter.CreateCounter<long>(
        "trynet.prices.read", "{assignment}", "Lästa priser, per utfall.");

    public static readonly Counter<long> TopAnalyses = Meter.CreateCounter<long>(
        "trynet.top_analysis.analyses", "{analysis}", "Dagliga topp 10-analyser, per utfall.");

    private static volatile Measurement<long>[] _funnel = [];

    public static readonly ObservableGauge<long> Funnel = Meter.CreateObservableGauge(
        "trynet.funnel.assignments", () => _funnel, "{assignment}", "Uppdrag per steg i tratten, period och källa.");

    public static void RecordFunnel(IEnumerable<Ai.FunnelCount> counts) =>
        _funnel = counts.Select(c => new Measurement<long>(c.Count,
            new KeyValuePair<string, object?>(Attributes.Step, c.Step),
            new KeyValuePair<string, object?>(Attributes.Period, c.Period),
            new KeyValuePair<string, object?>(Attributes.Source, c.Source))).ToArray();

    public static void RecordAiTokens(string promptVersion, long input, long output, long? reasoning = null)
    {
        var prompt = new KeyValuePair<string, object?>(Attributes.PromptVersion, promptVersion);
        AiTokens.Add(input, prompt, new(Attributes.TokenType, "in"));
        AiTokens.Add(output, prompt, new(Attributes.TokenType, "ut"));
        if (reasoning is > 0) AiTokens.Add(reasoning.Value, prompt, new(Attributes.TokenType, "resonemang"));
    }

    public static void Count(Counter<long> counter, long value, string outcome)
    {
        if (value > 0) counter.Add(value, new KeyValuePair<string, object?>(Attributes.Outcome, outcome));
    }

    public static Activity? StartRootActivity(string name) =>
        ActivitySource.StartActivity(name, ActivityKind.Internal, parentContext: default);

    public static class Attributes
    {

        public const string Source = "trynet.source";

        public const string Outcome = "trynet.outcome";

        public const string Count = "trynet.count";

        public const string PromptVersion = "trynet.prompt_version";

        public const string TokenType = "trynet.token_type";

        public const string Step = "trynet.step";

        public const string Period = "trynet.period";
    }
}
