using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trynet.Api.Data;
using Trynet.Api.Events;

namespace Trynet.Api.Candidates.Vocabulary;

public sealed class DatabaseCompetenceVocabulary(
    IServiceScopeFactory scopeFactory, ILogger<DatabaseCompetenceVocabulary> logger, TrynetEventRecorder? events = null) : ICompetenceVocabulary
{
    private readonly SemaphoreSlim _reloadLock = new(1, 1);
    private volatile Snapshot? _snapshot;

    public bool TryResolve(string rawSkill, out string canonicalTerm)
    {
        EnsureLoaded();

        if (string.IsNullOrWhiteSpace(rawSkill))
        {
            canonicalTerm = string.Empty;
            return false;
        }

        return _snapshot!.Lookup.TryGetValue(rawSkill.Trim(), out canonicalTerm!);
    }

    public IReadOnlyList<VocabularyEntry> Entries
    {
        get
        {
            EnsureLoaded();
            return _snapshot!.Entries;
        }
    }

    public string VersionId
    {
        get
        {
            EnsureLoaded();
            return _snapshot!.VersionId;
        }
    }

    private void EnsureLoaded()
    {
        if (_snapshot is null)
        {
            throw new InvalidOperationException(
                "DatabaseCompetenceVocabulary användes innan LoadAsync kördes — Program.cs ska " +
                "ladda vokabulären vid uppstart, före app.Run(). Det här är ett kodfel, inte ett " +
                "körningsfel som kan uppstå i drift.");
        }
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        await _reloadLock.WaitAsync(ct);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrynetDbContext>();

            List<VocabularyTermEntity> terms;
            try
            {
                terms = await db.VocabularyTerms
                    .Include(t => t.Synonyms)
                    .AsNoTracking()
                    .ToListAsync(ct);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                throw new InvalidOperationException(
                    "Vokabulärtabellerna (vocabulary_terms/vocabulary_synonyms) saknas i databasen. " +
                    "Kör migrationerna (t.ex. `docker compose up --build`, som kör dem automatiskt i " +
                    "utvecklingsmiljön) innan appen startar.", ex);
            }

            if (terms.Count == 0)
            {
                await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.VocabularyEmpty), null,
                    "Kompetensvokabulären i databasen är tom (0 termer).");
            }

            var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var entries = new List<VocabularyEntry>(terms.Count);

            foreach (var term in terms.OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                lookup[term.Name] = term.Name;
                var synonymNames = term.Synonyms
                    .OrderBy(s => s.Name, StringComparer.Ordinal)
                    .Select(s => s.Name)
                    .ToList();

                foreach (var synonym in synonymNames)
                {
                    lookup[synonym] = term.Name;
                }

                entries.Add(new VocabularyEntry(term.Name, synonymNames, term.CaseSensitive));
            }

            var versionId = VocabularyVersion.ComputeHash(entries);
            _snapshot = new Snapshot(lookup, entries, versionId);

            logger.LogInformation(
                "Kompetensvokabulären (laddad från databasen): {TermCount} termer, version {VersionId}.",
                entries.Count, versionId);
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    public Task ReloadAsync(CancellationToken ct) => LoadAsync(ct);

    private sealed record Snapshot(
        Dictionary<string, string> Lookup, IReadOnlyList<VocabularyEntry> Entries, string VersionId);
}
