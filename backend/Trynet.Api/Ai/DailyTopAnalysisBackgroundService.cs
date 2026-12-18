using System.Diagnostics;
using Trynet.Api.Telemetry;
using Microsoft.Extensions.Options;
using Trynet.Api.Events;

namespace Trynet.Api.Ai;

public sealed class DailyTopAnalysisBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<TopAnalysisJobOptions> options,
    ResolvedAiClientKind aiClientKind,
    TimeProvider timeProvider,
    ILogger<DailyTopAnalysisBackgroundService> logger,
    TrynetEventRecorder? events = null) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.LogInformation("De dagliga topp 10-analyserna är avstängda (TopAnalysisJob:Enabled).");
            return;
        }

        if (aiClientKind == ResolvedAiClientKind.Fake)
        {
            logger.LogInformation("De dagliga topp 10-analyserna körs inte utan Foundry (fejkad AI-klient).");
            return;
        }

        DateOnly? handled = null;
        try
        {
            using var timer = new PeriodicTimer(CheckInterval);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                var due = DailyTopAnalysisJob.DueDate(timeProvider.GetUtcNow(), options.Value.RunAt);
                if (due is null || due == handled) continue;
                if (await RunSafelyAsync(stoppingToken)) handled = due;
            }
        }
        catch (OperationCanceledException)
        {

        }
    }

    private async Task<bool> RunSafelyAsync(CancellationToken ct)
    {

        using var activity = TrynetTelemetry.StartRootActivity("daily-top-analysis");
        try
        {
            using var scope = scopeFactory.CreateScope();
            var ran = await scope.ServiceProvider.GetRequiredService<DailyTopAnalysisJob>().RunIfDueAsync(ct);
            activity?.SetTag(TrynetTelemetry.Attributes.Outcome, ran ? "korde" : "redan_gjord");
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {

            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.DailyCrashed).From(ex), null,
                "Oväntat fel i de dagliga topp 10-analyserna ({ErrorType}).", ex.GetType().Name);
            activity?.SetStatus(ActivityStatusCode.Error);
            return false;
        }
    }
}
