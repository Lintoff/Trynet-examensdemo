using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Trynet.Api.Identity;

public sealed class EasyAuthCurrentUser : ICurrentUser
{
    private readonly EasyAuthIdentity? _identity;
    private readonly AuthOptions _options;

    public EasyAuthCurrentUser(
        IHttpContextAccessor httpContextAccessor, IOptions<AuthOptions> options, IConfiguration configuration)
    {
        _options = options.Value;
        var headers = httpContextAccessor.HttpContext?.Request.Headers;
        _identity = headers is null
            ? null
            : EasyAuthPrincipalParser.Parse(
                headers, EasyAuthPrincipalParser.IsAuthEnabled(configuration["WEBSITE_AUTH_ENABLED"]));
    }

    private EasyAuthIdentity Identity =>
        _identity ?? throw new UnauthorizedAccessException(
            "Ingen inloggad användare (Easy Auth-identitet saknas eller Easy Auth är inte påslaget).");

    public string UserId => Identity.ObjectId;

    public string DisplayName => Identity.DisplayName;

    public string? Email => Identity.Email;

    public bool IsInMatchingGroup
    {
        get
        {

            _ = Identity;
            return _options.AllAuthenticatedAreMatchingGroup;
        }
    }

    public bool IsAdmin => _options.IsAdminObjectId(Identity.ObjectId) || IsSuperAdmin;

    public bool IsSuperAdmin => _options.IsSuperAdminObjectId(Identity.ObjectId);
}
