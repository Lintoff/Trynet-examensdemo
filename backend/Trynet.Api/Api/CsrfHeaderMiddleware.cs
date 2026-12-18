namespace Trynet.Api.Api;

public sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Trynet-Request";
    public const string HeaderValue = "1";

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;

        var changesState = !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method));

        if (changesState && context.Request.Headers[HeaderName].ToString() != HeaderValue)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    }
}
