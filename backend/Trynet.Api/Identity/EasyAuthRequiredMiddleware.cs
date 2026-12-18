using Microsoft.AspNetCore.Http;

namespace Trynet.Api.Identity;

public sealed class EasyAuthRequiredMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.Equals("/health", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var authEnabled = EasyAuthPrincipalParser.IsAuthEnabled(configuration["WEBSITE_AUTH_ENABLED"]);
        if (EasyAuthPrincipalParser.Parse(context.Request.Headers, authEnabled) is null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next(context);
    }
}
