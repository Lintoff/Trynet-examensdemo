using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Trynet.Api.Data;

namespace Trynet.Api.Ai.Price;

public sealed record PriceExtraction(
    [property: JsonPropertyName("outcome")] string Outcome,
    [property: JsonPropertyName("quote")] string? Quote,
    [property: JsonPropertyName("min")] decimal? Min,
    [property: JsonPropertyName("max")] decimal? Max,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("unit")] string? Unit,
    [property: JsonPropertyName("kind")] string? Kind);

public sealed record PriceReading(
    string Status, decimal? Min, decimal? Max, string? Currency, string? Unit, string? Kind, string? Quote);

public static class PriceExtractPrompt
{
    public const string Version = "price-extract-v1";
    public const int QuoteMaxLength = 200;

    public const string OutcomeAmount = "Belopp angivet";
    public const string OutcomeNoAmount = "Pris utan belopp";
    public const string OutcomeNone = "Inget pris";

    private static readonly Dictionary<string, string> Currencies = new(StringComparer.Ordinal)
    {
        ["SEK"] = "SEK", ["EUR"] = "EUR", ["Annan"] = "other",
    };

    private static readonly Dictionary<string, string> Units = new(StringComparer.Ordinal)
    {
        ["per timme"] = "hour", ["per dag"] = "day", ["per månad"] = "month",
        ["fast pris för hela uppdraget"] = "fixed", ["okänd"] = "unknown",
    };

    private static readonly Dictionary<string, string> Kinds = new(StringComparer.Ordinal)
    {
        ["takpris"] = "cap", ["riktpris"] = "approx", ["pris"] = "price",
    };

    public static string BuildSystemPrompt()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Trynet.Api.Ai.Prompts.price-extract-v1.system.txt")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static string BuildUserMessage(string title, string maskedText) =>
        $"<annons>\nTitel: {title}\n\n{maskedText}\n</annons>";

    public static JsonObject BuildResponseFormat()
    {
        static JsonObject Enum(params string?[] values)
        {
            var list = new JsonArray();
            foreach (var v in values) list.Add(v is null ? null : JsonValue.Create(v));
            return new JsonObject
            {
                ["type"] = values.Contains(null) ? new JsonArray("string", "null") : "string",
                ["enum"] = list,
            };
        }

        static JsonObject NullableNumber() => new() { ["type"] = new JsonArray("number", "null") };

        return new JsonObject
        {
            ["type"] = "json_schema",
            ["json_schema"] = new JsonObject
            {
                ["name"] = "price_extract_v1",
                ["strict"] = true,
                ["schema"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = false,
                    ["required"] = new JsonArray("outcome", "quote", "min", "max", "currency", "unit", "kind"),
                    ["properties"] = new JsonObject
                    {
                        ["outcome"] = Enum(OutcomeAmount, OutcomeNoAmount, OutcomeNone),
                        ["quote"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                        ["min"] = NullableNumber(),
                        ["max"] = NullableNumber(),
                        ["currency"] = Enum("SEK", "EUR", "Annan", null),
                        ["unit"] = Enum("per timme", "per dag", "per månad", "fast pris för hela uppdraget", "okänd", null),
                        ["kind"] = Enum("takpris", "riktpris", "pris", null),
                    },
                },
            },
        };
    }

    public static PriceExtraction Parse(string content) =>
        JsonSerializer.Deserialize<PriceExtraction>(content) ?? throw new JsonException("Tomt prissvar.");

    public static PriceReading Validate(PriceExtraction extraction, string sentText)
    {
        var unclear = new PriceReading(AssignmentPriceStatus.Unclear, null, null, null, null, null, null);
        if (extraction.Outcome == OutcomeNone)
        {
            return new PriceReading(AssignmentPriceStatus.None, null, null, null, null, null, null);
        }

        var quote = Collapse(extraction.Quote);
        if (quote.Length == 0 || quote.Length > QuoteMaxLength
            || !Collapse(sentText).Contains(quote, StringComparison.OrdinalIgnoreCase))
        {
            return unclear;
        }

        if (extraction.Outcome == OutcomeNoAmount)
        {
            return new PriceReading(AssignmentPriceStatus.NoAmount, null, null, null, null, null, quote);
        }

        if (extraction.Outcome != OutcomeAmount
            || extraction.Min is not { } min || extraction.Max is not { } max
            || min <= 0 || max < min
            || !AmountIn(quote, min) || !AmountIn(quote, max))
        {
            return unclear;
        }

        return new PriceReading(
            AssignmentPriceStatus.Amount, min, max,
            extraction.Currency is { } c && Currencies.TryGetValue(c, out var currency) ? currency : null,
            extraction.Unit is { } u && Units.TryGetValue(u, out var unit) ? unit : "unknown",
            extraction.Kind is { } k && Kinds.TryGetValue(k, out var kind) ? kind : "price",
            quote);
    }

    private static string Collapse(string? text) =>
        string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    internal static bool AmountIn(string quote, decimal amount)
    {
        var integer = decimal.Truncate(amount);
        var digits = integer.ToString(CultureInfo.InvariantCulture);
        var groups = new List<string>();
        for (var end = digits.Length; end > 0; end -= 3)
        {
            groups.Insert(0, digits[Math.Max(0, end - 3)..end]);
        }

        var pattern = string.Join(@"[   .,']?", groups);
        if (amount != integer)
        {
            var fraction = (amount - integer).ToString(CultureInfo.InvariantCulture)[2..].TrimEnd('0');
            pattern += "[.,]" + fraction + "0*";
        }

        return Regex.IsMatch(quote, $@"(?<!\d){pattern}(?!\d)", RegexOptions.None, TimeSpan.FromMilliseconds(100));
    }
}
