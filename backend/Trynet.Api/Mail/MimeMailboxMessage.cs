using MimeKit;

namespace Trynet.Api.Mail;

public static class MimeMailboxMessage
{

    static MimeMailboxMessage() => System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

    public static MailboxMessage From(MimeMessage message, string sourceMessageId, DateTimeOffset receivedAt) => new(
        SourceMessageId: sourceMessageId,
        InternetMessageId: string.IsNullOrWhiteSpace(message.MessageId) ? null : message.MessageId,
        ReceivedAt: receivedAt,
        FromAddress: message.From.Mailboxes.FirstOrDefault()?.Address,
        Subject: message.Subject ?? "",
        HtmlBody: message.HtmlBody,
        TextBody: message.TextBody);
}
