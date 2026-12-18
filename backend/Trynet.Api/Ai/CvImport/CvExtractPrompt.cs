using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Trynet.Api.Ai.CvImport;

public static class CvExtractPrompt
{
    public const string Version = "cv-extract-v2";

    private static readonly Lazy<string> SystemText = new(() => Read("cv-extract-v2.system.txt"));
    private static readonly Lazy<string> UserTemplate = new(() => Read("cv-extract-v2.user.txt"));

    public static string BuildSystemPrompt() => SystemText.Value;

    public static string BuildUserMessage(IEnumerable<string> vocabularyTerms, string maskedCvText) =>
        SimpleTemplateRenderer.Render(UserTemplate.Value, new Dictionary<string, string>
        {
            ["Kompetenslista"] = string.Join(", ", vocabularyTerms),
            ["Cv"] = Neutralize(maskedCvText),
        });

    public static JsonObject BuildResponseFormat()
    {
        static JsonObject Str() => new() { ["type"] = "string" };
        static JsonObject NullableInt() => new() { ["type"] = new JsonArray("integer", "null") };
        static JsonObject StrArray() => new() { ["type"] = "array", ["items"] = Str() };

        var work = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray("title", "company", "fromYear", "fromMonth", "toYear", "toMonth", "ongoing"),
            ["properties"] = new JsonObject
            {
                ["title"] = Str(),
                ["company"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                ["fromYear"] = NullableInt(),
                ["fromMonth"] = NullableInt(),
                ["toYear"] = NullableInt(),
                ["toMonth"] = NullableInt(),
                ["ongoing"] = new JsonObject { ["type"] = "boolean" },
            },
        };

        return new JsonObject
        {
            ["type"] = "json_schema",
            ["json_schema"] = new JsonObject
            {
                ["name"] = "cv_extract_v2",
                ["strict"] = true,
                ["schema"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = false,
                    ["required"] = new JsonArray("name", "location", "competences", "workExperiences", "educations", "certificates",
                        "freeText", "summary", "uncertain"),
                    ["properties"] = new JsonObject
                    {
                        ["name"] = Str(),
                        ["location"] = Str(),
                        ["competences"] = StrArray(),
                        ["workExperiences"] = new JsonObject { ["type"] = "array", ["items"] = work },
                        ["educations"] = StrArray(),
                        ["certificates"] = StrArray(),
                        ["freeText"] = Str(),
                        ["summary"] = Str(),
                        ["uncertain"] = StrArray(),
                    },
                },
            },
        };
    }

    internal static string Fingerprint() =>
        string.Join("␟", SystemText.Value, UserTemplate.Value, BuildResponseFormat().ToJsonString());

    public static CvExtraction Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<CvExtraction>(json)
                ?? throw new AiClientException("AI:ns svar på CV:t var tomt.");
        }
        catch (JsonException)
        {
            throw new AiClientException("AI:ns svar på CV:t gick inte att tolka.");
        }
    }

    private static string Neutralize(string text) => text.Replace('<', '‹').Replace('>', '›');

    private static string Read(string name)
    {
        var resource = $"Trynet.Api.Ai.Prompts.{name}";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Hittade inte den inbäddade prompten ({resource}).");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

public sealed record CvExtraction(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("competences")] IReadOnlyList<string>? Competences,
    [property: JsonPropertyName("workExperiences")] IReadOnlyList<CvWorkExperience>? WorkExperiences,
    [property: JsonPropertyName("educations")] IReadOnlyList<string>? Educations,
    [property: JsonPropertyName("certificates")] IReadOnlyList<string>? Certificates,
    [property: JsonPropertyName("freeText")] string? FreeText,
    [property: JsonPropertyName("summary")] string? Summary,
    [property: JsonPropertyName("uncertain")] IReadOnlyList<string>? Uncertain,
    [property: JsonPropertyName("location")] string? Location = null);

public sealed record CvWorkExperience(
    [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("company")] string? Company,
    [property: JsonPropertyName("fromYear")] int? FromYear,
    [property: JsonPropertyName("fromMonth")] int? FromMonth,
    [property: JsonPropertyName("toYear")] int? ToYear,
    [property: JsonPropertyName("toMonth")] int? ToMonth,
    [property: JsonPropertyName("ongoing")] bool Ongoing);

public interface ICvExtractionClient
{

    Task<(CvExtraction Extraction, AiResponseStamp Stamp)> ExtractAsync(
        string maskedCvText, IReadOnlyList<string> vocabularyTerms, CancellationToken ct);
}
