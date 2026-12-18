using Trynet.Api.Telemetry;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Matching;
using Trynet.Api.Events;

namespace Trynet.Api.Ai.Price;

public sealed record PriceReadSummary(int Read, int Amounts, int NoAmounts, int NoPrices, int Unclear, int Remaining, bool Stopped,
    long InputTokens, long OutputTokens);

public sealed class AssignmentPriceReader(
    TrynetDbContext db,
    IPriceExtractionClient client,
    AssignmentSnapshotCache snapshots,
    TimeProvider timeProvider,
    ILogger<AssignmentPriceReader> logger,
    TrynetEventRecorder? events = null)
{

    public const int MaxPerRun = 150;

    public async Task<PriceReadSummary> ReadPendingAsync(CancellationToken ct)
    {
        if (!client.IsAvailable)
        {
            logger.LogInformation("Prisläsningen hoppas över: Foundry är inte konfigurerad.");
            return new PriceReadSummary(0, 0, 0, 0, 0, 0, false, 0, 0);
        }

        var queue = (await db.Assignments.AsNoTracking()
                .Where(a => a.Description != null && a.Description != "")
                .OrderByDescending(a => a.FirstSeenAt)
                .Select(a => new { a.Id, a.Description, a.PriceTextHash })
                .ToListAsync(ct))
            .Where(a => a.PriceTextHash != Hash(a.Description!))
            .Select(a => a.Id)
            .ToList();

        int read = 0, amounts = 0, noAmounts = 0, noPrices = 0, unclear = 0;
        long inputTokens = 0, outputTokens = 0;
        var stopped = false;
        AiClientException? stoppedBy = null;
        foreach (var id in queue.Take(MaxPerRun))
        {
            var assignment = await db.Assignments.FirstOrDefaultAsync(a => a.Id == id, ct);
            if (assignment?.Description is not { Length: > 0 } description) continue;

            PriceReading reading;
            try
            {
                var masked = CandidateMasker.MaskContactDetails(description);
                var result = await client.ExtractAsync(CandidateMasker.MaskContactDetails(assignment.Title), masked, ct);
                inputTokens += result.Usage.InputTokens;
                outputTokens += result.Usage.OutputTokens;
                reading = PriceExtractPrompt.Validate(result.Extraction, masked);
            }
            catch (Exception ex) when (ex is JsonException or CandidateMaskingTimeoutException)
            {
                reading = new PriceReading(AssignmentPriceStatus.Unclear, null, null, null, null, null, null);
            }
            catch (AiClientException ex)
            {
                stopped = true;
                stoppedBy = ex;
                break;
            }

            Apply(assignment, reading, Hash(description), timeProvider.GetUtcNow());
            await db.SaveChangesAsync(ct);
            read++;
            switch (reading.Status)
            {
                case AssignmentPriceStatus.Amount: amounts++; break;
                case AssignmentPriceStatus.NoAmount: noAmounts++; break;
                case AssignmentPriceStatus.None: noPrices++; break;
                default: unclear++; break;
            }
        }

        if (read > 0) snapshots.MarkChanged();
        TrynetTelemetry.RecordAiTokens(PriceExtractPrompt.Version, inputTokens, outputTokens);
        TrynetTelemetry.Count(TrynetTelemetry.PricesRead, amounts, "belopp");
        TrynetTelemetry.Count(TrynetTelemetry.PricesRead, noAmounts, "utan_belopp");
        TrynetTelemetry.Count(TrynetTelemetry.PricesRead, noPrices, "utan_pris");
        TrynetTelemetry.Count(TrynetTelemetry.PricesRead, unclear, "oklart");
        var summary = new PriceReadSummary(read, amounts, noAmounts, noPrices, unclear, queue.Count - read, stopped, inputTokens, outputTokens);
        logger.LogInformation(
            "Prisläsning: {Read} uppdrag lästa ({Amounts} med belopp, {NoAmounts} utan belopp, {NoPrices} utan pris, {Unclear} oklara), " +
            "{Remaining} kvar i kön, {InputTokens} token in, {OutputTokens} token ut{Stopped}.",
            read, amounts, noAmounts, noPrices, unclear, summary.Remaining, inputTokens, outputTokens,
            stopped ? ", stoppad av ett fel i AI-anropet" : "");
        if (stoppedBy is not null)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.PriceStopped)
                { Function = TrynetEventFunctions.Price, Number = summary.Remaining }.From(stoppedBy), null,
                "Prisläsningen stoppades av ett fel i AI-anropet, HTTP-status {HttpStatus}; {Remaining} kvar i kön.",
                stoppedBy.HttpStatus, summary.Remaining);
        }

        return summary;
    }

    internal static void Apply(Assignment a, PriceReading reading, string textHash, DateTimeOffset now)
    {
        a.PriceStatus = reading.Status;
        a.PriceMin = reading.Min;
        a.PriceMax = reading.Max;
        a.PriceCurrency = reading.Currency;
        a.PriceUnit = reading.Unit;
        a.PriceKind = reading.Kind;
        a.PriceQuote = reading.Quote;
        a.PricePromptVersion = PriceExtractPrompt.Version;
        a.PriceReadAt = now;
        a.PriceTextHash = textHash;
    }

    internal static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
