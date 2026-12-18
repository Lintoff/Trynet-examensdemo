using Microsoft.EntityFrameworkCore;
using Trynet.Api.Api;
using Trynet.Api.Data;

namespace Trynet.Api.Identity;

public static class UserDisplayNames
{

    public static async Task RecordAsync(TrynetDbContext db, ICurrentUser currentUser, DateTimeOffset now, CancellationToken ct)
    {
        var name = currentUser.DisplayName.Trim();
        if (UserAuthorization.Check(currentUser) is not null || name.Length == 0
            || currentUser.UserId.Length > SavedAssignmentEntity.UserIdMaxLength)
        {
            return;
        }

        name = name.Length <= UserDisplayNameEntity.DisplayNameMaxLength ? name : name[..UserDisplayNameEntity.DisplayNameMaxLength];
        var row = await db.UserDisplayNames.FindAsync([currentUser.UserId], ct);
        if (row?.DisplayName == name)
        {
            return;
        }

        if (row is null)
        {
            db.UserDisplayNames.Add(new UserDisplayNameEntity { UserId = currentUser.UserId, DisplayName = name, UpdatedAt = now });
        }
        else
        {
            row.DisplayName = name;
            row.UpdatedAt = now;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {

            db.ChangeTracker.Clear();
        }
    }

    public static async Task<IReadOnlyDictionary<string, string>> LoadAsync(
        TrynetDbContext db, IEnumerable<string?> userIds, ICurrentUser currentUser, CancellationToken ct)
    {
        var ids = userIds.Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
        var names = ids.Count == 0
            ? new Dictionary<string, string>()
            : await db.UserDisplayNames.Where(u => ids.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.DisplayName, ct);
        if (!string.IsNullOrWhiteSpace(currentUser.UserId) && !string.IsNullOrWhiteSpace(currentUser.DisplayName))
        {
            names[currentUser.UserId] = currentUser.DisplayName.Trim();
        }

        return names;
    }

    public static string? Display(string? updatedBy, IReadOnlyDictionary<string, string> names) =>
        string.IsNullOrEmpty(updatedBy) || IsSystem(updatedBy) ? null
        : names.TryGetValue(updatedBy, out var name) ? name
        : null;

    public static bool IsSystem(string? updatedBy) =>
        updatedBy is VocabularyTermEntity.SeedActor or RoleEntity.SeedActor or LocationEntity.SeedActor;
}
