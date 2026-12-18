using Microsoft.AspNetCore.Routing;

namespace Trynet.Api.Events;

public sealed class UnhandledExceptionEventMiddleware(RequestDelegate next, TrynetEventRecorder events)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }

        catch (Exception ex) when (!(ex is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
            && ex is not BadHttpRequestException)
        {
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "okänd adress";
            await events.RecordAsync(new TrynetEvent(TrynetEventCodes.RequestCrashed)
            {
                Route = context.Request.Method + " " + route,
                Reason = ex.GetType().Name,
            });
            throw;
        }
    }
}
