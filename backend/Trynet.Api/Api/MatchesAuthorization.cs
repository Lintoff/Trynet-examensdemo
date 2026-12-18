using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public static class MatchesAuthorization
{

    public static IResult? Check(ICurrentUser currentUser) =>
        currentUser.IsInMatchingGroup ? null : Results.StatusCode(403);
}
