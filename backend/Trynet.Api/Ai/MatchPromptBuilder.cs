using System.Text;
using System.Text.Json.Nodes;

namespace Trynet.Api.Ai;

public sealed class MatchPromptBuilder
{

    public static MatchPromptBuilder Current => V6;

    public static MatchPromptBuilder V6 { get; } = new("match-v6", "match_v6", CandidateBlockTemplateV6, identifierProperty: "id");

    public string PromptVersion { get; }

    private const string CandidateBlockTemplateV6 =
        "<kandidat id=\"{{Alias}}\" namn=\"{{Name}}\">\n" +
        "<ort>{{Location}}</ort>\n" +
        "<kompetenser>{{Skills}}</kompetenser>\n" +
        "<arbetslivserfarenhet>\n{{WorkExperiences}}\n</arbetslivserfarenhet>\n" +
        "<utbildning>\n{{Educations}}\n</utbildning>\n" +
        "<certifikat>\n{{Certificates}}\n</certifikat>\n" +
        "<fritext>{{FreeText}}</fritext>\n" +
        "</kandidat>";

    private const int MaxCvTextLength = 8_000;

    private readonly string _candidateBlockTemplate;
    private readonly string _schemaName;
    private readonly string _identifierProperty;
    private readonly Lazy<string> _systemPromptText;
    private readonly Lazy<string> _userMessageTemplate;

    private MatchPromptBuilder(string promptVersion, string schemaName, string candidateBlockTemplate,
        string identifierProperty)
    {
        _candidateBlockTemplate = candidateBlockTemplate;
        _identifierProperty = identifierProperty;
        PromptVersion = promptVersion;
        _schemaName = schemaName;
        _systemPromptText = new Lazy<string>(() => ReadEmbeddedResource($"Trynet.Api.Ai.Prompts.{promptVersion}.system.txt"));
        _userMessageTemplate = new Lazy<string>(() => ReadEmbeddedResource($"Trynet.Api.Ai.Prompts.{promptVersion}.user.txt"));
    }

    public string BuildSystemPrompt() => _systemPromptText.Value;

    public string BuildUserMessage(string title, string? location, string? description, IReadOnlyList<MaskedCandidate> candidates)
    {
        var candidateBlocks = string.Join("\n", candidates.Select(BuildCandidateBlock));

        var values = new Dictionary<string, string>
        {
            ["Title"] = Neutralize(title),
            ["Location"] = DescribeOrPlaceholder(location, "(saknas)"),
            ["Description"] = DescribeOrPlaceholder(description, "(saknas – bara titeln finns)"),
            ["Count"] = candidates.Count.ToString(),
            ["Kandidater"] = candidateBlocks,
        };

        return SimpleTemplateRenderer.Render(_userMessageTemplate.Value, values);
    }

    public JsonObject BuildResponseFormat(IReadOnlyList<string> aliases)
    {
        var aliasEnum = new JsonArray(aliases.Select(a => (JsonNode)JsonValue.Create(a)).ToArray());

        var candidateSchema = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray(_identifierProperty, "recommendation", "rationale", "supporting_skills", "gaps"),
            ["properties"] = new JsonObject
            {
                [_identifierProperty] = new JsonObject { ["type"] = "string", ["enum"] = aliasEnum },
                ["recommendation"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("rekommenderas", "mojlig", "avstar"),
                },
                ["rationale"] = new JsonObject { ["type"] = "string" },
                ["supporting_skills"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                },
                ["gaps"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                },
            },
        };

        var schema = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray("basis", "listing_gaps", "abstain_all", "abstain_reason", "candidates"),
            ["properties"] = new JsonObject
            {
                ["basis"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("tillrackligt", "tunt", "otillrackligt"),
                },
                ["listing_gaps"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "string" },
                },
                ["abstain_all"] = new JsonObject { ["type"] = "boolean" },
                ["abstain_reason"] = new JsonObject { ["type"] = new JsonArray("string", "null") },
                ["candidates"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = candidateSchema,
                },
            },
        };

        return new JsonObject
        {
            ["type"] = "json_schema",
            ["json_schema"] = new JsonObject
            {
                ["name"] = _schemaName,
                ["strict"] = true,
                ["schema"] = schema,
            },
        };
    }

    internal string ComputeVersionFingerprint(IReadOnlyList<string> sampleAliases)
    {
        var schemaJson = BuildResponseFormat(sampleAliases).ToJsonString();
        return string.Join(
            "␟",
            _systemPromptText.Value,
            _userMessageTemplate.Value,
            _candidateBlockTemplate,
            schemaJson);
    }

    private string BuildCandidateBlock(MaskedCandidate candidate)
    {
        var values = new Dictionary<string, string>
        {

            ["Alias"] = candidate.Alias,
            ["Name"] = DescribeOrPlaceholder(candidate.Name, "(saknas)").Replace('"', '”'),
            ["Location"] = DescribeOrPlaceholder(candidate.Location, "(saknas)"),
            ["Skills"] = candidate.Skills.Count > 0
                ? Neutralize(string.Join(", ", candidate.Skills))
                : "(inga registrerade)",
            ["WorkExperiences"] = Lines(candidate.MaskedWorkExperiences?.Select(w =>
                string.Join(" · ", new[] { w.Title, w.Company, w.Period }.Where(part => !string.IsNullOrWhiteSpace(part))))),
            ["Educations"] = Lines(candidate.MaskedEducations),
            ["Certificates"] = Lines(candidate.MaskedCertificates),
            ["FreeText"] = DescribeOrPlaceholder(Truncate(string.Join("\n\n",
                new[] { candidate.MaskedProfile, candidate.MaskedCvText }.Where(t => !string.IsNullOrWhiteSpace(t)))), "(saknas)"),
        };

        return SimpleTemplateRenderer.Render(_candidateBlockTemplate, values);
    }

    private static string Lines(IEnumerable<string>? items)
    {
        var lines = items?.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => "- " + Neutralize(i)).ToList() ?? [];
        return lines.Count == 0 ? "(saknas)" : Truncate(string.Join("\n", lines))!;
    }

    private static string? Truncate(string? text) =>
        text is not null && text.Length > MaxCvTextLength
            ? text[..MaxCvTextLength] + "\n[avkortad]"
            : text;

    private static string DescribeOrPlaceholder(string? value, string placeholder) =>
        string.IsNullOrWhiteSpace(value) ? placeholder : Neutralize(value);

    private static string Neutralize(string text) => text.Replace('<', '‹').Replace('>', '›');

    private static string ReadEmbeddedResource(string resourceName)
    {
        var assembly = typeof(MatchPromptBuilder).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Hittade inte den inbäddade prompten ({resourceName}). Kontrollera att den är " +
                "markerad som EmbeddedResource i Trynet.Api.csproj.");

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
