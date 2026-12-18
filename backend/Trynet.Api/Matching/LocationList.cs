using System.Text.Json;
using System.Text.Json.Serialization;
using Trynet.Api.Candidates.Vocabulary;

namespace Trynet.Api.Matching;

public sealed record LocationEntry(
    Guid Id, string Name, string Kind, Guid? CountyId, IReadOnlyList<string> Synonyms, bool CaseSensitive);

public sealed class LocationList
{
    private const string ResourceName = "Trynet.Api.Matching.orter.json";

    private readonly AssignmentTermMatcher _matcher;
    private readonly Dictionary<string, LocationEntry> _byName;

    public LocationList(IReadOnlyList<LocationEntry> entries)
    {
        Entries = entries;
        _byName = entries.ToDictionary(e => e.Name, StringComparer.Ordinal);
        _matcher = new AssignmentTermMatcher(entries
            .Select(e => new VocabularyEntry(e.Name, e.Synonyms, e.CaseSensitive))
            .ToList());
    }

    public IReadOnlyList<LocationEntry> Entries { get; }

    public IReadOnlyList<Guid> Match(string? location)
    {
        if (string.IsNullOrWhiteSpace(location)) return [];
        var result = new List<Guid>();
        foreach (var tie in _matcher.Match(location, null, null).Select(name => _byName[name]).GroupBy(e => TextNormalization.Norm(e.Name)))
        {
            var entries = tie.ToList();
            if (entries.Count > 1)
            {
                var exact = entries.Where(e => WrittenExactly(location, e)).ToList();
                if (exact.Count > 0) entries = exact;
            }

            result.AddRange(entries.Select(e => e.Id));
        }

        return result;
    }

    private static bool WrittenExactly(string text, LocationEntry entry) =>
        new[] { entry.Name }.Concat(entry.Synonyms)
            .Any(form => System.Globalization.CultureInfo.InvariantCulture.CompareInfo
                .IndexOf(text, form, System.Globalization.CompareOptions.IgnoreCase) >= 0);

    public static LocationSeed ReadEmbedded()
    {
        using var stream = typeof(LocationList).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Ortlistan saknas som inbäddad resurs ({ResourceName}).");
        return JsonSerializer.Deserialize<LocationSeed>(stream)
            ?? throw new InvalidOperationException("Ortlistan är tom.");
    }
}

public sealed record LocationSeed(
    [property: JsonPropertyName("counties")] IReadOnlyList<LocationSeedCounty> Counties,
    [property: JsonPropertyName("municipalities")] IReadOnlyList<LocationSeedMunicipality> Municipalities,
    [property: JsonPropertyName("special")] IReadOnlyList<LocationSeedSpecial> Special);

public sealed record LocationSeedCounty(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("synonyms")] IReadOnlyList<string> Synonyms);

public sealed record LocationSeedMunicipality(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("county")] string County,
    [property: JsonPropertyName("synonyms")] IReadOnlyList<string> Synonyms,
    [property: JsonPropertyName("caseSensitive")] bool CaseSensitive);

public sealed record LocationSeedSpecial(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("synonyms")] IReadOnlyList<string> Synonyms);
