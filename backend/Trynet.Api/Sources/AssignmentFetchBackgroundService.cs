using System.Diagnostics;
using Trynet.Api.Telemetry;
using Microsoft.Extensions.Options;
using Trynet.Api.Events;

namespace Trynet.Api.Sources;

public sealed class AssignmentFetchBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<AssignmentFetchOptions> options,
    ILogger<AssignmentFetchBackgroundService> logger,
    TrynetEventRecorder? events = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("Schemalagd hämtning av uppdrag är avstängd (AssignmentFetch:Enabled).");
            return;
        }

        var isFirstRunAfterStartup = true;

        try
        {
            if (options.Value.InitialDelay > TimeSpan.Zero)
            {
                await Task.Delay(options.Value.InitialDelay, stoppingToken);
            }

            using var timer = new PeriodicTimer(options.Value.Interval);
            while (true)
            {
                await RunOnceSafelyAsync(isFirstRunAfterStartup, stoppingToken);
                isFirstRunAfterStartup = false;

                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {

        }
    }

    private async Task RunOnceSafelyAsync(bool isFirstRunAfterStartup, CancellationToken ct)
    {

        using var activity = TrynetTelemetry.StartRootActivity("assignment-fetch");
        try
        {
            using var scope = scopeFactory.CreateScope();
            var job = scope.ServiceProvider.GetRequiredService<AssignmentFetchJob>();
            await job.RunAllAsync(isFirstRunAfterStartup, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {

            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.SourceFetchCrashed).From(ex), ex,
                "Oväntat fel i schemalagd hämtning av uppdrag.");
            activity?.SetStatus(ActivityStatusCode.Error);
        }

        try
        {
            using var priceActivity = TrynetTelemetry.ActivitySource.StartActivity("price-read");
            using var scope = scopeFactory.CreateScope();
            var summary = await scope.ServiceProvider.GetRequiredService<Ai.Price.AssignmentPriceReader>().ReadPendingAsync(ct);
            priceActivity?.SetTag(TrynetTelemetry.Attributes.Count, summary.Read);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.PriceCrashed).From(ex), ex,
                "Oväntat fel i prisläsningen efter hämtningen.");
            activity?.SetStatus(ActivityStatusCode.Error);
        }
    }
}
