using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trynet.Api.Data;

namespace Trynet.Api.Matching;

public sealed class DatabaseLocationList(IServiceScopeFactory scopeFactory, ILogger<DatabaseLocationList> logger)
{
    private readonly SemaphoreSlim _reloadLock = new(1, 1);
    private volatile LocationList? _current;

    public LocationList Current => _current ?? throw new InvalidOperationException(
        "DatabaseLocationList användes innan LoadAsync kördes — Program.cs ska ladda ortlistan vid uppstart.");

    public async Task LoadAsync(CancellationToken ct)
    {
        await _reloadLock.WaitAsync(ct);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrynetDbContext>();

            List<LocationEntity> rows;
            try
            {
                rows = await db.Locations.Include(l => l.Synonyms).AsNoTracking().ToListAsync(ct);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                throw new InvalidOperationException(
                    "Orttabellerna (locations/location_synonyms) saknas i databasen. Kör migrationerna innan appen startar.", ex);
            }

            _current = new LocationList(rows
                .OrderBy(r => r.Name, StringComparer.Ordinal)
                .Select(r => new LocationEntry(r.Id, r.Name, r.Kind, r.CountyId,
                    r.Synonyms.OrderBy(s => s.Name, StringComparer.Ordinal).Select(s => s.Name).ToList(), r.CaseSensitive))
                .ToList());

            logger.LogInformation("Ortlistan (laddad från databasen): {LocationCount} orter.", rows.Count);
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    public Task ReloadAsync(CancellationToken ct) => LoadAsync(ct);
}
