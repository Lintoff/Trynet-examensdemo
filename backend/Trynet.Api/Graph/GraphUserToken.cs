using System.Globalization;

namespace Trynet.Api.Graph;

public interface IGraphUserToken
{

    string GetAccessToken();
}

public sealed class EasyAuthGraphUserToken(IHttpContextAccessor httpContextAccessor, TimeProvider timeProvider)
    : IGraphUserToken
{
    internal const string AccessTokenHeader = "X-MS-TOKEN-AAD-ACCESS-TOKEN";
    internal const string ExpiresOnHeader = "X-MS-TOKEN-AAD-EXPIRES-ON";

    public string GetAccessToken()
    {
        var headers = httpContextAccessor.HttpContext?.Request.Headers;
        var token = headers?[AccessTokenHeader].ToString();
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new GraphLoginRequiredException();
        }

        var expiresOn = headers![ExpiresOnHeader].ToString();
        if (DateTimeOffset.TryParse(expiresOn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expires)
            && expires <= timeProvider.GetUtcNow())
        {
            throw new GraphLoginRequiredException();
        }

        return token;
    }
}

public sealed class GraphLoginRequiredException()
    : Exception("Trynet har ingen giltig inloggning mot Microsoft 365 för dig. Logga in igen.")
{
    public const string Code = "graph-login-required";
}
