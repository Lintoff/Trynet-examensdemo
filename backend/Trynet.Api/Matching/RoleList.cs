using System.Text.Json;
using System.Text.Json.Serialization;
using Trynet.Api.Candidates.Vocabulary;

namespace Trynet.Api.Matching;

public sealed class RoleList
{
    private const string ResourceName = "Trynet.Api.Matching.rollista.json";

    private readonly AssignmentTermMatcher _matcher;
    private readonly Dictionary<string, string> _areaByRole;

    public static readonly IReadOnlyList<string> Areas =
    [
        "Moln, infrastruktur och arbetsplats",
        "Säkerhet",
        "Utveckling och arkitektur",
        "Data och AI",
        "IT-drift och ITSM",
        "Projekt, agilt och ledning",
        "Verksamhet, analys och design",
        "Affärssystem och plattformar",
    ];

    public RoleList() : this(ReadEmbedded())
    {
    }

    internal RoleList(IReadOnlyList<RoleEntry> roles)
    {
        Roles = roles;
        _areaByRole = roles.ToDictionary(r => r.Role, r => r.Area, StringComparer.Ordinal);
        _matcher = new AssignmentTermMatcher(roles.Select(r => new VocabularyEntry(r.Role, r.Synonyms)).ToList());
    }

    public IReadOnlyList<RoleEntry> Roles { get; }

    public IReadOnlyList<string> Match(string? title) => _matcher.Match(title, null, null);

    public string AreaOf(string role) => _areaByRole[role];

    public static IReadOnlyList<RoleEntry> ReadEmbedded()
    {
        using var stream = typeof(RoleList).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Rollistan saknas som inbäddad resurs ({ResourceName}).");
        return JsonSerializer.Deserialize<List<RoleEntry>>(stream)
            ?? throw new InvalidOperationException("Rollistan är tom.");
    }
}

public sealed record RoleEntry(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("area")] string Area,
    [property: JsonPropertyName("synonyms")] IReadOnlyList<string> Synonyms);
