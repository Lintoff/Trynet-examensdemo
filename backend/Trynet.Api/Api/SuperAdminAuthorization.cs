using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public static class SuperAdminAuthorization
{

    public static IResult? Check(ICurrentUser currentUser) =>
        AdminAuthorization.Check(currentUser) is null && currentUser.IsSuperAdmin
            ? null
            : Results.StatusCode(403);
}
