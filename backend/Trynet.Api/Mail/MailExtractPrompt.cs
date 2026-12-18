using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Trynet.Api.Ai;

namespace Trynet.Api.Mail;

public sealed record MailExtraction(string Status, bool Partial, string Issue, List<MailExtractedAssignment> Assignments);
public sealed record MailExtractedAssignment(string Title, string Broker, string Company, string Location,
    string Reference, string Url, string Description);

public interface IMailExtractionClient
{
    Task<MailExtraction> ExtractAsync(string text, CancellationToken ct);
}

public static class MailExtractPrompt
{
    public const string Version = "mail-extract-v1";
    public static string BuildSystemPrompt()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Trynet.Api.Ai.Prompts.mail-extract-v1.system.txt")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static JsonObject BuildResponseFormat()
    {
        static JsonObject Str() => new() { ["type"] = "string" };
        var names = new[] { "title", "broker", "company", "location", "reference", "url", "description" };
        var properties = new JsonObject();
        foreach (var name in names) properties[name] = Str();
        return new JsonObject
        {
            ["type"] = "json_schema",
            ["json_schema"] = new JsonObject
            {
                ["name"] = "mail_extract_v1", ["strict"] = true,
                ["schema"] = new JsonObject
                {
                    ["type"] = "object", ["additionalProperties"] = false,
                    ["required"] = new JsonArray("status", "partial", "issue", "assignments"),
                    ["properties"] = new JsonObject
                    {
                        ["status"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("Tolkad", "Inget uppdrag", "Kunde inte tolkas") },
                        ["partial"] = new JsonObject { ["type"] = "boolean" }, ["issue"] = Str(),
                        ["assignments"] = new JsonObject
                        {
                            ["type"] = "array", ["items"] = new JsonObject
                            {
                                ["type"] = "object", ["additionalProperties"] = false,
                                ["required"] = new JsonArray(names.Select(n => (JsonNode?)JsonValue.Create(n)).ToArray()),
                                ["properties"] = properties,
                            },
                        },
                    },
                },
            },
        };
    }

    public static MailExtraction Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var name in new[] { "status", "partial", "issue", "assignments" })
                if (!doc.RootElement.TryGetProperty(name, out _)) throw new JsonException();
            var result = JsonSerializer.Deserialize<MailExtraction>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            if (result.Status is not ("Tolkad" or "Inget uppdrag" or "Kunde inte tolkas") || result.Issue is null
                || result.Assignments is null || result.Assignments.Count > 100
                || (result.Status == "Tolkad") != (result.Assignments.Count > 0)
                || (result.Partial && result.Status != "Tolkad")) throw new JsonException();
            foreach (var a in result.Assignments)
                if (a is null || string.IsNullOrWhiteSpace(a.Title) || a.Broker is null || a.Company is null
                    || a.Location is null || a.Reference is null || a.Url is null || a.Description is null) throw new JsonException();
            return result;
        }
        catch (JsonException) { throw new AiClientException("AI:ns mejlsvar hade fel format. Försök igen."); }
    }
}

public sealed class UnavailableMailExtractionClient : IMailExtractionClient
{
    public Task<MailExtraction> ExtractAsync(string text, CancellationToken ct) =>
        throw new AiClientException("Mejltolkning kräver Foundry.");
}
