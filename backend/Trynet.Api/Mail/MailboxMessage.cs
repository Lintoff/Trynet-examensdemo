namespace Trynet.Api.Mail;

public sealed record MailboxMessage(
    string SourceMessageId,
    string? InternetMessageId,
    DateTimeOffset ReceivedAt,
    string? FromAddress,
    string Subject,
    string? HtmlBody,
    string? TextBody)
{

    public override string ToString() => $"Mejl {SourceMessageId}";
}
