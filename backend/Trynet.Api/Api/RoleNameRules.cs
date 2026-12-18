using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Matching;

namespace Trynet.Api.Api;

public sealed record RoleNameConflict(bool IsRole, string ExistingName, string RoleName, Guid RoleId);

public static class RoleNameRules
{

    public static string Normalize(string name) =>
        string.Join(' ', TextNormalization.Norm(name).Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries));

    public static string? Validate(string? rawName, out string name, out string normalizedName)
    {
        var error = VocabularyNameRules.Validate(rawName, out name, out _);
        normalizedName = Normalize(name);
        if (error is null && normalizedName.Length == 0) return "Namnet måste innehålla något annat än bindestreck.";
        return error;
    }

    public static async Task<RoleNameConflict?> FindConflictAsync(
        TrynetDbContext db, string normalizedName, Guid? excludeRoleId, CancellationToken ct)
    {
        var role = await db.Roles.AsNoTracking()
            .Where(r => r.NormalizedName == normalizedName && (excludeRoleId == null || r.Id != excludeRoleId))
            .Select(r => new { r.Id, r.Name }).FirstOrDefaultAsync(ct);
        if (role is not null) return new RoleNameConflict(true, role.Name, role.Name, role.Id);

        var synonym = await db.RoleSynonyms.AsNoTracking()
            .Where(s => s.NormalizedName == normalizedName && (excludeRoleId == null || s.RoleId != excludeRoleId))
            .Join(db.Roles, s => s.RoleId, r => r.Id, (s, r) => new { s.Name, RoleName = r.Name, RoleId = r.Id })
            .FirstOrDefaultAsync(ct);
        return synonym is null ? null : new RoleNameConflict(false, synonym.Name, synonym.RoleName, synonym.RoleId);
    }
}
