using Trynet.Api.Api;
using Trynet.Api.Identity;

namespace Trynet.Api.Telemetry;

public sealed record FrontendTelemetryConfigDto(string CollectorUrl, string Environment, string Version);

public static class FrontendTelemetryConfig
{
    public const string CollectorUrlSetting = "Faro:CollectorUrl";

    public static IResult Handle(ICurrentUser currentUser, IConfiguration configuration, IWebHostEnvironment environment)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;

        var url = configuration[CollectorUrlSetting];
        if (string.IsNullOrWhiteSpace(url)) return Results.NoContent();

        return Results.Ok(new FrontendTelemetryConfigDto(
            url.Trim(),
            environment.EnvironmentName,
            TelemetryRegistration.ReadVersion(configuration, environment.ContentRootPath)));
    }
}
