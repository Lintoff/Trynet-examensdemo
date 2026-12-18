namespace Trynet.Api.Identity;

public sealed class StubCurrentUser(
    string userId = "demoadmin",
    string displayName = "Lokal utvecklare",
    bool isInMatchingGroup = true,
    bool isAdmin = false,
    string? email = null,
    bool isSuperAdmin = false)
    : ICurrentUser
{
    public string? Email { get; } = email;

    public string UserId { get; } = userId;

    public string DisplayName { get; } = displayName;

    public bool IsInMatchingGroup { get; } = isInMatchingGroup;

    public bool IsAdmin { get; } = isAdmin || isSuperAdmin;

    public bool IsSuperAdmin { get; } = isSuperAdmin;
}
