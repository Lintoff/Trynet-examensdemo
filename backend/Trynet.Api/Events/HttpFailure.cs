using System.Net.Http;
using Trynet.Api.Ai;

namespace Trynet.Api.Events;

public static class HttpFailure
{

    public static int? StatusOf(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: { } status } => (int)status,
        AiClientException { HttpStatus: { } status } => status,
        _ => null,
    };

    public static string ReasonOf(Exception ex) => StatusOf(ex) is { } status
        ? $"HTTP {status}"
        : ex is TaskCanceledException or TimeoutException ? "Tidsgräns" : ex.GetType().Name;
}
