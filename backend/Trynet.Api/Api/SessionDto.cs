using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record SessionDto(
    string? DisplayName,
    string? Email,
    bool IsAdmin,
    bool IsInMatchingGroup,
    bool IsTestEnvironment,
    bool SignOutAvailable,
    bool IsSuperAdmin)
{

    public static SessionDto Create(ICurrentUser currentUser, string environmentName)
    {
        return new SessionDto(
            DisplayName: string.IsNullOrWhiteSpace(currentUser.DisplayName) ? null : currentUser.DisplayName,
            Email: string.IsNullOrWhiteSpace(currentUser.Email) ? null : currentUser.Email,
            IsAdmin: AdminAuthorization.Check(currentUser) is null,
            IsInMatchingGroup: currentUser.IsInMatchingGroup,
            IsTestEnvironment: TrynetEnvironments.IsTest(environmentName),
            SignOutAvailable: !CurrentUserStartupValidator.ShouldUseStub(environmentName),
            IsSuperAdmin: SuperAdminAuthorization.Check(currentUser) is null);
    }
}
