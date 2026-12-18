using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Trynet.Api.Candidates;

namespace Trynet.Api.Ai.CvImport;

public sealed record ProfileAddition(string Kind, string TermId, string Value, WorkExperienceEntry? Work,
    string Reason, string Support);
public sealed record ProfileAdditionsResponse(List<ProfileAddition> Suggestions, List<string> ReviewNotes);
public interface IProfileAdditionsClient
{
    Task<ProfileAdditionsResponse> SuggestAsync(string input, CancellationToken ct);
}

public static class ProfileAdditionsPrompt
{
    public const string Version = "profile-additions-v1";
    public static string BuildSystemPrompt()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Trynet.Api.Ai.Prompts.profile-additions-v1.system.txt")!;
        using var reader = new StreamReader(stream); return reader.ReadToEnd();
    }
    public static JsonObject BuildResponseFormat()
    {
        static JsonObject Str() => new() { ["type"] = "string" };
        static JsonObject NullableInt() => new() { ["type"] = new JsonArray("integer", "null") };
        var work = new JsonObject
        {
            ["type"] = new JsonArray("object", "null"), ["additionalProperties"] = false,
            ["required"] = new JsonArray("title", "company", "fromYear", "fromMonth", "toYear", "toMonth", "ongoing"),
            ["properties"] = new JsonObject
            {
                ["title"] = Str(), ["company"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                ["fromYear"] = NullableInt(), ["fromMonth"] = NullableInt(), ["toYear"] = NullableInt(), ["toMonth"] = NullableInt(),
                ["ongoing"] = new JsonObject { ["type"] = "boolean" },
            },
        };
        return new JsonObject
        {
            ["type"] = "json_schema", ["json_schema"] = new JsonObject
            {
                ["name"] = "profile_additions_v1", ["strict"] = true,
                ["schema"] = new JsonObject
                {
                    ["type"] = "object", ["additionalProperties"] = false,
                    ["required"] = new JsonArray("suggestions", "reviewNotes"),
                    ["properties"] = new JsonObject
                    {
                        ["reviewNotes"] = new JsonObject { ["type"] = "array", ["items"] = Str() },
                        ["suggestions"] = new JsonObject
                        {
                            ["type"] = "array", ["items"] = new JsonObject
                            {
                                ["type"] = "object", ["additionalProperties"] = false,
                                ["required"] = new JsonArray("kind", "termId", "value", "work", "reason", "support"),
                                ["properties"] = new JsonObject
                                {
                                    ["kind"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("competence", "work", "education", "certificate", "text") },
                                    ["termId"] = Str(), ["value"] = Str(), ["work"] = work, ["reason"] = Str(),
                                    ["support"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("Stöds av underlaget", "Behöver bekräftas") },
                                },
                            },
                        },
                    },
                },
            },
        };
    }
    public static ProfileAdditionsResponse Parse(string json)
    {
        try
        {
            var response = JsonSerializer.Deserialize<ProfileAdditionsResponse>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (response?.Suggestions is null || response.ReviewNotes is null || response.Suggestions.Count > 100
                || response.ReviewNotes.Count > 30 || response.ReviewNotes.Any(n => n is null || n.Length > 1000)) throw new JsonException();
            foreach (var s in response.Suggestions)
                if (s is null || s.Kind is not ("competence" or "work" or "education" or "certificate" or "text")
                    || s.TermId is null || s.Value is null || s.Value.Length > 4000 || string.IsNullOrWhiteSpace(s.Reason) || s.Reason.Length > 1000
                    || s.Support is not ("Stöds av underlaget" or "Behöver bekräftas") || (s.Kind == "work") != (s.Work is not null)) throw new JsonException();
            return response;
        }
        catch (JsonException) { throw new AiClientException("AI-förslagen hade fel format. Försök igen."); }
    }
}

public sealed class UnavailableProfileAdditionsClient : IProfileAdditionsClient
{
    public Task<ProfileAdditionsResponse> SuggestAsync(string input, CancellationToken ct) =>
        throw new AiClientException("Profilförslag kräver Foundry.");
}
