namespace Trynet.Api.Mail;

public interface IMailboxReader
{

    Task<MailboxReadResult> ReadInboxAsync(DateTimeOffset receivedFrom, int maxMessages, CancellationToken ct);

    Task<MailboxMessage?> ReadMessageAsync(string sourceMessageId, DateTimeOffset receivedAt, CancellationToken ct);
}

public sealed record MailboxReadResult(IReadOnlyList<MailboxMessage> Messages, bool HasMore);
