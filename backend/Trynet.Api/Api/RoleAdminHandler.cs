using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;

namespace Trynet.Api.Api;

public sealed class RoleAdminHandler(TrynetDbContext db, DatabaseRoleList roleList, ICurrentUser currentUser)
{
    private static readonly Comparer<string> SwedishOrder =
        Comparer<string>.Create(CultureInfo.GetCultureInfo("sv-SE").CompareInfo.Compare);

    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var roles = await db.Roles.Include(r => r.Synonyms).AsNoTracking().ToListAsync(ct);
        var names = await UserDisplayNames.LoadAsync(db, roles.Select(r => r.UpdatedBy), currentUser, ct);

        var dtos = roles
            .OrderBy(r => AreaOrder(r.Area))
            .ThenBy(r => r.Name, SwedishOrder)
            .Select(r => ToDto(r, names))
            .ToList();

        return Results.Ok(new RoleAdminListDto(RoleList.Areas, dtos));
    }

    public async Task<IResult> CreateAsync(CreateRoleRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var error = ValidateName(request.Name, out var name, out var normalizedName) ?? ValidateArea(request.Area);
        if (error is not null)
        {
            return error;
        }

        var conflict = await CheckNameConflictAsync(normalizedName, excludeRoleId: null, ct);
        if (conflict is not null)
        {
            return conflict;
        }

        var role = new RoleEntity
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = normalizedName,
            Area = request.Area!,
            UpdatedBy = currentUser.UserId,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.Roles.Add(role);

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadRoleListAsync();

        return Results.Ok(await ToDtoAsync(role, ct));
    }

    public async Task<IResult> UpdateAsync(Guid id, UpdateRoleRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var role = await db.Roles.Include(r => r.Synonyms).FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return Results.NotFound();
        }

        var error = ValidateName(request.Name, out var newName, out var normalizedNewName) ?? ValidateArea(request.Area);
        if (error is not null)
        {
            return error;
        }

        var oldName = role.Name;
        var normalizedChanged = !string.Equals(normalizedNewName, role.NormalizedName, StringComparison.Ordinal);

        if (normalizedChanged)
        {
            var conflict = await CheckNameConflictAsync(normalizedNewName, excludeRoleId: role.Id, ct);
            if (conflict is not null)
            {
                return conflict;
            }

            if (role.Synonyms.Any(s => s.NormalizedName == normalizedNewName))
            {
                return Results.BadRequest(
                    "Det nya namnet är redan en synonym till den här rollen. Ta bort synonymen först om " +
                    "du vill byta namn till den.");
            }
        }

        role.Name = newName;
        role.NormalizedName = normalizedNewName;
        role.Area = request.Area!;
        role.UpdatedBy = currentUser.UserId;
        role.UpdatedAt = DateTimeOffset.UtcNow;

        if (normalizedChanged && request.KeepOldNameAsSynonym)
        {
            db.RoleSynonyms.Add(new RoleSynonymEntity
            {
                Id = Guid.NewGuid(),
                RoleId = role.Id,
                Name = oldName,
                NormalizedName = RoleNameRules.Normalize(oldName),
            });
        }

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadRoleListAsync();

        return Results.Ok(await ReadDtoAsync(role.Id, ct));
    }

    public async Task<IResult> DeleteAsync(Guid id, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var role = await db.Roles.Include(r => r.Synonyms).FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return Results.NotFound();
        }

        db.RoleSynonyms.RemoveRange(role.Synonyms);
        db.Roles.Remove(role);

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadRoleListAsync();

        return Results.NoContent();
    }

    public async Task<IResult> AddSynonymAsync(Guid id, AddRoleSynonymRequest request, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return Results.NotFound();
        }

        var nameError = ValidateName(request.Name, out var name, out var normalizedName);
        if (nameError is not null)
        {
            return nameError;
        }

        if (string.Equals(normalizedName, role.NormalizedName, StringComparison.Ordinal))
        {
            return Results.BadRequest("En synonym kan inte vara samma som rollens eget namn.");
        }

        var conflict = await CheckNameConflictAsync(normalizedName, excludeRoleId: null, ct);
        if (conflict is not null)
        {
            return conflict;
        }

        db.RoleSynonyms.Add(new RoleSynonymEntity
        {
            Id = Guid.NewGuid(),
            RoleId = role.Id,
            Name = name,
            NormalizedName = normalizedName,
        });
        role.UpdatedBy = currentUser.UserId;
        role.UpdatedAt = DateTimeOffset.UtcNow;

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadRoleListAsync();

        return Results.Ok(await ReadDtoAsync(role.Id, ct));
    }

    public async Task<IResult> RemoveSynonymAsync(Guid id, Guid synonymId, CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (role is null)
        {
            return Results.NotFound();
        }

        var synonym = await db.RoleSynonyms.FirstOrDefaultAsync(s => s.Id == synonymId && s.RoleId == id, ct);
        if (synonym is null)
        {
            return Results.NotFound();
        }

        db.RoleSynonyms.Remove(synonym);
        role.UpdatedBy = currentUser.UserId;
        role.UpdatedAt = DateTimeOffset.UtcNow;

        var writeConflict = await TrySaveChangesAsync(ct);
        if (writeConflict is not null)
        {
            return writeConflict;
        }

        await ReloadRoleListAsync();

        return Results.NoContent();
    }

    public IResult Export()
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        var entries = roleList.Current.Roles
            .OrderBy(r => AreaOrder(r.Area))
            .ThenBy(r => r.Role, SwedishOrder)
            .ToList();

        var bytes = JsonSerializer.SerializeToUtf8Bytes(entries);
        return Results.File(bytes, contentType: "application/json", fileDownloadName: "rollista.json");
    }

    private static int AreaOrder(string area)
    {
        var index = RoleList.Areas.ToList().IndexOf(area);
        return index < 0 ? int.MaxValue : index;
    }

    private static IResult? ValidateArea(string? area) =>
        area is not null && RoleList.Areas.Contains(area, StringComparer.Ordinal)
            ? null
            : Results.BadRequest("Välj ett av de åtta områdena.");

    private static IResult? ValidateName(string? rawName, out string name, out string normalizedName)
    {
        var error = RoleNameRules.Validate(rawName, out name, out normalizedName);
        return error is null ? null : Results.BadRequest(error);
    }

    private async Task<IResult?> CheckNameConflictAsync(string normalizedName, Guid? excludeRoleId, CancellationToken ct)
    {
        var conflict = await RoleNameRules.FindConflictAsync(db, normalizedName, excludeRoleId, ct);
        if (conflict is null)
        {
            return null;
        }

        return Results.BadRequest(new AdminNameConflictDto(
            conflict.IsRole
                ? $"Rollen \"{conflict.ExistingName}\" finns redan (versaler, accenter och bindestreck räknas inte)."
                : $"\"{conflict.ExistingName}\" finns redan som synonym till rollen \"{conflict.RoleName}\".",
            conflict.RoleId));
    }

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
                "Ändringen kunde inte sparas. Rollen kan ha ändrats samtidigt — ladda om listan och försök igen.");
        }
    }

    private Task ReloadRoleListAsync() => roleList.ReloadAsync(CancellationToken.None);

    private async Task<RoleAdminRoleDto> ReadDtoAsync(Guid id, CancellationToken ct) =>
        await ToDtoAsync(await db.Roles.Include(r => r.Synonyms).AsNoTracking().FirstAsync(r => r.Id == id, ct), ct);

    private async Task<RoleAdminRoleDto> ToDtoAsync(RoleEntity role, CancellationToken ct) =>
        ToDto(role, await UserDisplayNames.LoadAsync(db, [role.UpdatedBy], currentUser, ct));

    private static RoleAdminRoleDto ToDto(RoleEntity role, IReadOnlyDictionary<string, string> names) => new(
        role.Id,
        role.Name,
        role.Area,
        role.Synonyms
            .OrderBy(s => s.Name, SwedishOrder)
            .Select(s => new RoleAdminSynonymDto(s.Id, s.Name))
            .ToList(),
        UserDisplayNames.Display(role.UpdatedBy, names),
        role.UpdatedAt,
        UserDisplayNames.IsSystem(role.UpdatedBy));
}
