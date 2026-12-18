using System.Text.Json;
using System.Text.Json.Serialization;

namespace Trynet.Api.Candidates.Vocabulary;

public sealed class EmbeddedCompetenceVocabulary : ICompetenceVocabulary
{
    private const string ResourceName = "Trynet.Api.Candidates.Vocabulary.kompetenslista.json";

    private readonly Dictionary<string, string> _canonicalTermByRawSkill;

    public EmbeddedCompetenceVocabulary()
    {
        var (lookup, entries, versionId) = Load();
        _canonicalTermByRawSkill = lookup;
        Entries = entries;
        VersionId = versionId;
    }

    public bool TryResolve(string rawSkill, out string canonicalTerm)
    {
        if (string.IsNullOrWhiteSpace(rawSkill))
        {
            canonicalTerm = string.Empty;
            return false;
        }

        return _canonicalTermByRawSkill.TryGetValue(rawSkill.Trim(), out canonicalTerm!);
    }

    public IReadOnlyList<VocabularyEntry> Entries { get; }

    public string VersionId { get; }

    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    private static (Dictionary<string, string> Lookup, IReadOnlyList<VocabularyEntry> Entries, string VersionId) Load() =>
        Parse(ReadEmbeddedResourceBytes());

    internal static byte[] ReadEmbeddedResourceBytes()
    {
        var assembly = typeof(EmbeddedCompetenceVocabulary).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Hittade inte den inbäddade kompetensvokabulären ({ResourceName}). Kontrollera " +
                "att kompetenslista.json är markerad som EmbeddedResource i Trynet.Api.csproj.");

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    internal static (Dictionary<string, string> Lookup, IReadOnlyList<VocabularyEntry> Entries, string VersionId) Parse(byte[] rawBytes)
    {
        var contentBytes = StripLeadingUtf8Bom(rawBytes);

        var entries = JsonSerializer.Deserialize<List<VocabularyJsonEntry>>(contentBytes)
            ?? throw new InvalidOperationException(
                "Kompetensvokabulären (kompetenslista.json) kunde inte tolkas som JSON.");

        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            lookup[entry.Term] = entry.Term;
            foreach (var synonym in entry.Synonyms)
            {
                lookup[synonym] = entry.Term;
            }
        }

        var vocabularyEntries = entries
            .Select(e => new VocabularyEntry(e.Term, e.Synonyms, e.CaseSensitive))
            .ToList();

        var versionId = VocabularyVersion.ComputeHash(vocabularyEntries);

        return (lookup, vocabularyEntries, versionId);
    }

    private static byte[] StripLeadingUtf8Bom(byte[] bytes) =>
        bytes.Length >= Utf8Bom.Length && bytes.AsSpan(0, Utf8Bom.Length).SequenceEqual(Utf8Bom)
            ? bytes[Utf8Bom.Length..]
            : bytes;

    private sealed record VocabularyJsonEntry(
        [property: JsonPropertyName("term")] string Term,
        [property: JsonPropertyName("synonyms")] List<string> Synonyms,
        [property: JsonPropertyName("caseSensitive")] bool CaseSensitive = false);
}
