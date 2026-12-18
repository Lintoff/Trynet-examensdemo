using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public static class AdminAuthorization
{

    public static IResult? Check(ICurrentUser currentUser) =>
        currentUser.IsAdmin && currentUser.IsInMatchingGroup && !string.IsNullOrWhiteSpace(currentUser.UserId)
            ? null
            : Results.StatusCode(403);
}
