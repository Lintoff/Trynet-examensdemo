namespace Trynet.Api.Api;

public sealed record RoleAdminListDto(IReadOnlyList<string> Areas, IReadOnlyList<RoleAdminRoleDto> Roles);

public sealed record RoleAdminRoleDto(
    Guid Id,
    string Name,
    string Area,
    IReadOnlyList<RoleAdminSynonymDto> Synonyms,
    string? UpdatedBy,
    DateTimeOffset UpdatedAt,
    bool UpdatedBySystem);

public sealed record RoleAdminSynonymDto(Guid Id, string Name);

public sealed record CreateRoleRequest(string? Name, string? Area);

public sealed record UpdateRoleRequest(string? Name, string? Area, bool KeepOldNameAsSynonym);

public sealed record AddRoleSynonymRequest(string? Name);
