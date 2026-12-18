using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Trynet.Api.Candidates.Vocabulary;

public static class VocabularyVersion
{
    public static string ComputeHash(IReadOnlyList<VocabularyEntry> entries)
    {

        var canonical = entries
            .OrderBy(e => e.Term, StringComparer.Ordinal)
            .Select(e => new CanonicalEntry(
                e.Term,
                e.CaseSensitive,
                e.Synonyms.OrderBy(s => s, StringComparer.Ordinal).ToArray()))
            .ToArray();

        var json = JsonSerializer.Serialize(canonical);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }

    private sealed record CanonicalEntry(string term, bool caseSensitive, string[] synonyms);
}
