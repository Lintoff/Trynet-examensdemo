using Microsoft.EntityFrameworkCore;
using Trynet.Api.Api;
using Trynet.Api.Data;
using Trynet.Api.Graph;
using Trynet.Api.Identity;
using Trynet.Api.Events;

namespace Trynet.Api.Mail;

public sealed class MailImportHandler(
    TrynetDbContext db,
    IMailboxReader reader,
    MailImportService importService,
    MailImportLock importLock,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ILogger<MailImportHandler> logger,
    TrynetEventRecorder? events = null)
{
    public const int MaxMessagesPerRead = 50;

    public async Task<IResult> HandleAsync(CancellationToken ct)
    {
        var denied = AdminAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        if (!await importLock.Semaphore.WaitAsync(0, ct))
        {
            return Error(StatusCodes.Status409Conflict, "mail-import-running", "En inläsning av mejl pågår redan. Försök igen om en stund.");
        }

        try
        {
            var now = timeProvider.GetUtcNow();
            var receivedFrom = await MailReadWindow.ReceivedFromAsync(db, now, ct);
            var read = await reader.ReadInboxAsync(receivedFrom, MaxMessagesPerRead, ct);
            var again = await ReadNotInterpretedAgainAsync(read.Messages, now, ct);
            var result = await importService.ImportAsync(
                importService.UsesAi ? read.Messages.OrderBy(m => m.ReceivedAt).Concat(again).ToList()
                    : read.Messages.Concat(again).OrderBy(m => m.ReceivedAt).ToList(), ct);
            return Results.Ok(new MailImportResponse(
                result.Interpreted + result.NotInterpreted + result.Ignored + result.Partial,
                result.AssignmentsCreated,
                result.AssignmentsUpdated,
                result.NotInterpretedSubjects,
                read.HasMore || result.HasMore, result.Ignored, result.PartialSubjects ?? [], result.AiErrors,
                result.NotInterpretedReasons ?? [], result.PartialReasons ?? []));
        }
        catch (GraphLoginRequiredException ex)
        {
            return Error(StatusCodes.Status401Unauthorized, GraphLoginRequiredException.Code, ex.Message);
        }
        catch (MailboxAccessDeniedException ex)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.MailAccessDenied) { Source = "Graph", HttpStatus = 403 }, null,
                "Den inloggade fick inte läsa brevlådan.");
            return Error(StatusCodes.Status403Forbidden, MailboxAccessDeniedException.Code, ex.Message);
        }
        catch (MailboxUnavailableException ex)
        {

            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.MailStopped)
                { Source = "Graph", Reason = ex.Reason.ToString(), HttpStatus = ex.HttpStatus }, null,
                "Mejlhämtning stoppad: orsak {Reason}, HTTP-status {HttpStatus}", ex.Reason, ex.HttpStatus);
            return Error(StatusCodes.Status503ServiceUnavailable, MailboxUnavailableException.Code, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {

            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.MailCrashed).From(ex), null,
                "Inläsningen av mejl misslyckades ({ExceptionType})", ex.GetType().Name);
            return Error(StatusCodes.Status500InternalServerError, "mail-import-failed", "Inläsningen av mejl misslyckades. Försök igen om en stund.");
        }
        finally
        {
            importLock.Semaphore.Release();
        }
    }

    private async Task<List<MailboxMessage>> ReadNotInterpretedAgainAsync(
        IReadOnlyList<MailboxMessage> read, DateTimeOffset now, CancellationToken ct)
    {
        var readIds = read.Select(m => m.SourceMessageId).ToHashSet(StringComparer.Ordinal);
        var since = now - MailReadWindow.RetryNotInterpretedWithin;
        var earlier = await db.MailMessages
            .Where(m => m.Status == MailInterpretationStatus.NotInterpreted && m.ReceivedAt >= since)
            .OrderBy(m => m.ImportedAt)
            .ThenBy(m => m.ReceivedAt)
            .Take(MaxMessagesPerRead)
            .Select(m => new { m.SourceMessageId, m.ReceivedAt })
            .ToListAsync(ct);

        var messages = new List<MailboxMessage>();
        foreach (var mail in earlier.Where(m => !readIds.Contains(m.SourceMessageId)))
        {
            if (await reader.ReadMessageAsync(mail.SourceMessageId, mail.ReceivedAt, ct) is { } message)
            {
                messages.Add(message);
            }
        }

        return messages;
    }

    private static IResult Error(int status, string code, string message) =>
        Results.Json(new MailImportErrorDto(code, message), statusCode: status);
}

public sealed record MailImportResponse(
    int NewMails, int AssignmentsCreated, int AssignmentsUpdated, IReadOnlyList<string> NotInterpretedSubjects, bool HasMore, int Ignored = 0,
    IReadOnlyList<string>? PartialSubjects = null, int AiErrors = 0,
    IReadOnlyList<string>? NotInterpretedReasons = null, IReadOnlyList<string>? PartialReasons = null);

public sealed record MailImportErrorDto(string Code, string Message);

public sealed class MailImportLock
{
    public SemaphoreSlim Semaphore { get; } = new(1, 1);
}
