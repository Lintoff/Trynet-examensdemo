using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trynet.Api.Data;
using Trynet.Api.Events;

namespace Trynet.Api.Matching;

public sealed class DatabaseRoleList(IServiceScopeFactory scopeFactory, ILogger<DatabaseRoleList> logger, TrynetEventRecorder? events = null)
{
    private readonly SemaphoreSlim _reloadLock = new(1, 1);
    private volatile RoleList? _current;

    public RoleList Current => _current ?? throw new InvalidOperationException(
        "DatabaseRoleList användes innan LoadAsync kördes — Program.cs ska ladda rollistan vid " +
        "uppstart, före app.Run(). Det här är ett kodfel, inte ett körningsfel som kan uppstå i drift.");

    public async Task LoadAsync(CancellationToken ct)
    {
        await _reloadLock.WaitAsync(ct);
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrynetDbContext>();

            List<RoleEntity> roles;
            try
            {
                roles = await db.Roles.Include(r => r.Synonyms).AsNoTracking().ToListAsync(ct);
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                throw new InvalidOperationException(
                    "Rolltabellerna (roles/role_synonyms) saknas i databasen. Kör migrationerna innan " +
                    "appen startar.", ex);
            }

            if (roles.Count == 0)
            {
                await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.RolesEmpty), null,
                    "Rollistan i databasen är tom (0 roller).");
            }

            _current = new RoleList(roles
                .OrderBy(r => r.Name, StringComparer.Ordinal)
                .Select(r => new RoleEntry(
                    r.Name,
                    r.Area,
                    r.Synonyms.OrderBy(s => s.Name, StringComparer.Ordinal).Select(s => s.Name).ToList()))
                .ToList());

            logger.LogInformation("Rollistan (laddad från databasen): {RoleCount} roller.", roles.Count);
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    public Task ReloadAsync(CancellationToken ct) => LoadAsync(ct);
}
