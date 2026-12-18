using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed class VocabularyAdminHandler(
    TrynetDbContext db,
    DatabaseCompetenceVocabulary vocabulary,
    ICurrentUser currentUser)
{
    private static readonly CompareInfo SwedishCompareInfo = CultureInfo.GetCultureInfo("sv-SE").CompareInfo;

    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var terms = await db.VocabularyTerms.Include(t => t.Synonyms).AsNoTracking().ToListAsync(ct);
        var names = await UserDisplayNames.LoadAsync(db, terms.Select(t => t.UpdatedBy), currentUser, ct);

        var dtos = terms
            .OrderBy(t => t.Name, Comparer<string>.Create((a, b) => SwedishCompareInfo.Compare(a, b)))
            .Select(t => ToDto(t, names))
            .ToList();

        return Results.Ok(dtos);
    }

    public async Task<IResult> CreateTermAsync(CreateVocabularyTermRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var nameError = ValidateName(request.Name, out var name, out var normalizedName);
        if (nameError is not null)
        {
            return nameError;
        }

        var conflict = await CheckNameConflictAsync(normalizedName, excludeTermId: null, ct);
        if (conflict is not null)
        {
            return conflict;
        }

        var term = new VocabularyTermEntity
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = normalizedName,
            CaseSensitive = request.CaseSensitive,
            UpdatedBy = currentUser.UserId,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.VocabularyTerms.Add(term);

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadVocabularyAsync();

        return Results.Ok(await ToDtoAsync(term, ct));
    }

    public async Task<IResult> RenameTermAsync(Guid id, UpdateVocabularyTermRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var term = await db.VocabularyTerms.Include(t => t.Synonyms).FirstOrDefaultAsync(t => t.Id == id, ct);
        if (term is null)
        {
            return Results.NotFound();
        }

        var nameError = ValidateName(request.Name, out var newName, out var normalizedNewName);
        if (nameError is not null)
        {
            return nameError;
        }

        var oldName = term.Name;

        var normalizedChanged = !string.Equals(normalizedNewName, term.NormalizedName, StringComparison.Ordinal);
        var nameChangedOrdinal = !string.Equals(newName, oldName, StringComparison.Ordinal);

        if (normalizedChanged)
        {
            var conflict = await CheckNameConflictAsync(normalizedNewName, excludeTermId: term.Id, ct);
            if (conflict is not null)
            {
                return conflict;
            }

            if (term.Synonyms.Any(s => s.NormalizedName == normalizedNewName))
            {
                return Results.BadRequest(
                    "Det nya namnet är redan en synonym till den här termen. Ta bort synonymen " +
                    "först om du vill byta namn till den.");
            }
        }

        var isRelational = db.Database.IsRelational();
        await using var transaction = isRelational ? await db.Database.BeginTransactionAsync(ct) : null;

        term.Name = newName;
        term.NormalizedName = normalizedNewName;
        term.CaseSensitive = request.CaseSensitive;
        term.UpdatedBy = currentUser.UserId;
        term.UpdatedAt = DateTimeOffset.UtcNow;

        if (nameChangedOrdinal)
        {
            if (request.KeepOldNameAsSynonym)
            {
                db.VocabularySynonyms.Add(new VocabularySynonymEntity
                {
                    Id = Guid.NewGuid(),
                    TermId = term.Id,
                    Name = oldName,
                    NormalizedName = NormalizeName(oldName),
                });
            }
        }

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        await ReloadVocabularyAsync();

        var refreshed = await db.VocabularyTerms.Include(t => t.Synonyms).AsNoTracking()
            .FirstAsync(t => t.Id == term.Id, ct);
        return Results.Ok(await ToDtoAsync(refreshed, ct));
    }

    public async Task<IResult> DeleteTermAsync(Guid id, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var term = await db.VocabularyTerms.Include(t => t.Synonyms).FirstOrDefaultAsync(t => t.Id == id, ct);
        if (term is null)
        {
            return Results.NotFound();
        }

        var profileCount = await db.Set<CandidateSkillEntity>().CountAsync(s => s.TermId == id, ct);
        if (profileCount > 0)
        {
            return Results.Conflict(new VocabularyTermUsageDto(profileCount));
        }

        db.VocabularySynonyms.RemoveRange(term.Synonyms);
        db.VocabularyTerms.Remove(term);

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadVocabularyAsync();

        return Results.NoContent();
    }

    public async Task<IResult> GetUsageAsync(Guid id, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var term = await db.VocabularyTerms.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        if (term is null)
        {
            return Results.NotFound();
        }

        var profileCount = await db.Set<CandidateSkillEntity>().CountAsync(s => s.TermId == id, ct);
        return Results.Ok(new VocabularyTermUsageDto(profileCount));
    }

    public async Task<IResult> AddSynonymAsync(Guid id, AddVocabularySynonymRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var term = await db.VocabularyTerms.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (term is null)
        {
            return Results.NotFound();
        }

        var nameError = ValidateName(request.Name, out var name, out var normalizedName);
        if (nameError is not null)
        {
            return nameError;
        }

        if (string.Equals(normalizedName, term.NormalizedName, StringComparison.Ordinal))
        {
            return Results.BadRequest("En synonym kan inte vara samma som termens eget namn.");
        }

        var conflict = await CheckNameConflictAsync(normalizedName, excludeTermId: null, ct);
        if (conflict is not null)
        {
            return conflict;
        }

        db.VocabularySynonyms.Add(new VocabularySynonymEntity
        {
            Id = Guid.NewGuid(),
            TermId = term.Id,
            Name = name,
            NormalizedName = normalizedName,
        });
        term.UpdatedBy = currentUser.UserId;
        term.UpdatedAt = DateTimeOffset.UtcNow;

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadVocabularyAsync();

        var refreshed = await db.VocabularyTerms.Include(t => t.Synonyms).AsNoTracking()
            .FirstAsync(t => t.Id == term.Id, ct);
        return Results.Ok(await ToDtoAsync(refreshed, ct));
    }

    public async Task<IResult> RemoveSynonymAsync(Guid id, Guid synonymId, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var term = await db.VocabularyTerms.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (term is null)
        {
            return Results.NotFound();
        }

        var synonym = await db.VocabularySynonyms.FirstOrDefaultAsync(s => s.Id == synonymId && s.TermId == id, ct);
        if (synonym is null)
        {
            return Results.NotFound();
        }

        db.VocabularySynonyms.Remove(synonym);
        term.UpdatedBy = currentUser.UserId;
        term.UpdatedAt = DateTimeOffset.UtcNow;

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadVocabularyAsync();

        return Results.NoContent();
    }

    public async Task<IResult> ExportAsync(CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var terms = await db.VocabularyTerms.Include(t => t.Synonyms).AsNoTracking().ToListAsync(ct);
        var entries = terms
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .Select(t => new VocabularyExportEntryDto(
                t.Id,
                t.Name,
                t.Synonyms.Select(s => s.Name).OrderBy(s => s, StringComparer.Ordinal).ToList(),
                t.CaseSensitive))
            .ToList();

        var bytes = JsonSerializer.SerializeToUtf8Bytes(entries, ExportJson);
        return Results.File(bytes, contentType: "application/json", fileDownloadName: "kompetenslista.json");
    }

    private static readonly JsonSerializerOptions ExportJson = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private async Task<IResult?> CheckNameConflictAsync(string normalizedName, Guid? excludeTermId, CancellationToken ct)
    {
        var conflict = await VocabularyNameRules.FindConflictAsync(db, normalizedName, excludeTermId, ct);
        if (conflict is null)
        {
            return null;
        }

        return Results.BadRequest(new AdminNameConflictDto(
            conflict.IsTerm
                ? $"Kompetensen \"{conflict.ExistingName}\" finns redan (versaler och gemener räknas lika)."
                : $"\"{conflict.ExistingName}\" finns redan som synonym till kompetensen \"{conflict.TermName}\".",
            conflict.TermId,
            conflict.SynonymId));
    }

    private static IResult? ValidateName(string? rawName, out string name, out string normalizedName)
    {
        var error = VocabularyNameRules.Validate(rawName, out name, out normalizedName);
        return error is null ? null : Results.BadRequest(error);
    }

    private static string NormalizeName(string name) => VocabularyNameRules.Normalize(name);

    private async Task<IResult?> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(
                "Ändringen kunde inte sparas. Termen kan ha tagits i bruk eller ändrats samtidigt — ladda om listan och försök igen.");
        }
    }

    private Task ReloadVocabularyAsync() => vocabulary.ReloadAsync(CancellationToken.None);

    private async Task<VocabularyAdminTermDto> ToDtoAsync(VocabularyTermEntity term, CancellationToken ct) =>
        ToDto(term, await UserDisplayNames.LoadAsync(db, [term.UpdatedBy], currentUser, ct));

    private static VocabularyAdminTermDto ToDto(VocabularyTermEntity term, IReadOnlyDictionary<string, string> names) => new(
        term.Id,
        term.Name,
        term.CaseSensitive,
        term.Synonyms
            .OrderBy(s => s.Name, Comparer<string>.Create((a, b) => SwedishCompareInfo.Compare(a, b)))
            .Select(s => new VocabularyAdminSynonymDto(s.Id, s.Name))
            .ToList(),
        UserDisplayNames.Display(term.UpdatedBy, names),
        term.UpdatedAt,
        UserDisplayNames.IsSystem(term.UpdatedBy));
}
