using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public static class UserAuthorization
{

    public static IResult? Check(ICurrentUser currentUser) =>
        currentUser.IsInMatchingGroup && !string.IsNullOrWhiteSpace(currentUser.UserId)
            ? null
            : Results.StatusCode(403);
}
