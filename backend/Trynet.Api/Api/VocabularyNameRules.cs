using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;

namespace Trynet.Api.Api;

public sealed record VocabularyNameConflict(bool IsTerm, string ExistingName, string TermName, Guid TermId, Guid? SynonymId = null);

public static class VocabularyNameRules
{
    public const int MaxNameLength = 200;
    public const string TermIndexName = "ix_vocabulary_terms_normalized_name";
    public const string SynonymIndexName = "ix_vocabulary_synonyms_normalized_name";
    private static readonly TextInfo SwedishText = CultureInfo.GetCultureInfo("sv-SE").TextInfo;

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    public static string? Validate(string? rawName, out string name, out string normalizedName)
    {
        name = (rawName ?? string.Empty).Trim();
        normalizedName = Normalize(name);
        if (name.Length == 0) return "Namnet får inte vara tomt.";
        if (name.Length > MaxNameLength) return $"Namnet får vara högst {MaxNameLength} tecken.";
        return null;
    }

    public static string CapitalizeFirst(string name) =>
        name.Length == 0 ? name : SwedishText.ToUpper(name[0]) + name[1..];

    public static async Task<VocabularyNameConflict?> FindConflictAsync(TrynetDbContext db, string normalizedName,
        Guid? excludeTermId, CancellationToken ct, Guid? excludeSynonymId = null)
    {
        var term = await db.VocabularyTerms.AsNoTracking()
            .Where(t => t.NormalizedName == normalizedName && (excludeTermId == null || t.Id != excludeTermId))
            .Select(t => new { t.Id, t.Name }).FirstOrDefaultAsync(ct);
        if (term is not null) return new VocabularyNameConflict(true, term.Name, term.Name, term.Id);

        var synonym = await db.VocabularySynonyms.AsNoTracking()
            .Where(s => s.NormalizedName == normalizedName && (excludeTermId == null || s.TermId != excludeTermId)
                && (excludeSynonymId == null || s.Id != excludeSynonymId))
            .Join(db.VocabularyTerms, s => s.TermId, t => t.Id, (s, t) => new { s.Id, s.Name, TermName = t.Name, TermId = t.Id })
            .FirstOrDefaultAsync(ct);
        return synonym is null ? null : new VocabularyNameConflict(false, synonym.Name, synonym.TermName, synonym.TermId, synonym.Id);
    }
}
