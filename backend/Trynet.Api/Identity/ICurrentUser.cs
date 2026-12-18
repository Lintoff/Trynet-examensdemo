namespace Trynet.Api.Identity;

public interface ICurrentUser
{
    string UserId { get; }

    string DisplayName { get; }

    bool IsInMatchingGroup { get; }

    bool IsAdmin { get; }

    bool IsSuperAdmin { get; }

    string? Email { get; }
}
