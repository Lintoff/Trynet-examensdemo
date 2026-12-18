using MimeKit;
using MimeKit.Utils;

namespace Trynet.Api.Mail;

public sealed class LocalEmlMailboxReader(string folderPath, ILogger<LocalEmlMailboxReader> logger) : IMailboxReader
{
    public async Task<MailboxReadResult> ReadInboxAsync(DateTimeOffset receivedFrom, int maxMessages, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxMessages);
        if (!Directory.Exists(folderPath))
        {
            throw new DirectoryNotFoundException(
                $"Mappen med exempelmejl finns inte: {folderPath}. Lägg .eml-filer direkt i demo-mail/.");
        }

        var messages = new List<MailboxMessage>();
        var unreadable = 0;
        foreach (var path in Directory.EnumerateFiles(folderPath, "*.eml", SearchOption.TopDirectoryOnly))
        {
            try
            {
                messages.Add(await LoadAsync(path, ct));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                unreadable++;
            }
        }

        if (unreadable > 0)
        {
            logger.LogWarning("{Count} .eml-filer i mappen med exempelmejl kunde inte läsas och hoppades över.", unreadable);
        }

        var inWindow = messages
            .Where(m => m.ReceivedAt >= receivedFrom)
            .OrderBy(m => m.ReceivedAt)
            .ThenBy(m => m.SourceMessageId, StringComparer.Ordinal)
            .ToList();
        return new MailboxReadResult(inWindow.Take(maxMessages).ToList(), inWindow.Count > maxMessages);
    }

    public async Task<MailboxMessage?> ReadMessageAsync(string sourceMessageId, DateTimeOffset receivedAt, CancellationToken ct)
    {
        var path = Path.Combine(folderPath, Path.GetFileName(sourceMessageId));
        return File.Exists(path) ? await LoadAsync(path, ct) : null;
    }

    private static async Task<MailboxMessage> LoadAsync(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        var message = await MimeMessage.LoadAsync(stream, ct);
        return MimeMailboxMessage.From(message, Path.GetFileName(path), message.Headers.Contains(HeaderId.Date) || message.Headers.Contains(HeaderId.Received) ? ReceivedAt(message) : File.GetLastWriteTimeUtc(path));
    }

    private static DateTimeOffset ReceivedAt(MimeMessage message)
    {
        var received = message.Headers.FirstOrDefault(h => h.Id == HeaderId.Received)?.Value;
        var semicolon = received?.LastIndexOf(';') ?? -1;
        if (semicolon >= 0 && DateUtils.TryParse(received![(semicolon + 1)..].Trim(), out var receivedAt))
        {
            return receivedAt;
        }

        if (message.Date != DateTimeOffset.MinValue)
        {
            return message.Date;
        }

        throw new FormatException("Mejlet saknar både Received och Date.");
    }
}
