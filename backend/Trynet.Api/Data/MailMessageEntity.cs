using System.Security.Cryptography;
using System.Text;
using Trynet.Api.Mail;

namespace Trynet.Api.Data;

public enum MailInterpretationStatus
{

    Interpreted,

    PartiallyInterpreted,

    NotInterpreted,

    Ignored,
}

public class MailMessageEntity
{
    public const int SourceMessageIdMaxLength = 512;
    public const int SenderDomainMaxLength = 255;
    public const int ParserMaxLength = 64;
    public const int SubjectMaxLength = 300;

    public Guid Id { get; set; }

    public required string MessageIdHash { get; set; }

    public required string SourceMessageId { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public string? SenderDomain { get; set; }

    public MailInterpretationStatus Status { get; set; }

    public string? Parser { get; set; }

    public int AssignmentCount { get; set; }

    public string? Subject { get; set; }

    public DateTimeOffset ImportedAt { get; set; }

    public static MailMessageEntity Create(
        MailboxMessage message, MailInterpretationStatus status, string? parser, int assignmentCount,
        DateTimeOffset importedAt, string? senderAddress = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(assignmentCount);
        return new MailMessageEntity
        {
            Id = Guid.NewGuid(),
            MessageIdHash = HashMessageId(message),
            SourceMessageId = message.SourceMessageId,
            ReceivedAt = message.ReceivedAt,
            SenderDomain = SenderDomainOf(senderAddress ?? message.FromAddress),
            Status = status,
            Parser = parser,
            AssignmentCount = assignmentCount,
            Subject = status is MailInterpretationStatus.NotInterpreted or MailInterpretationStatus.PartiallyInterpreted ? Shorten(message.Subject.Trim()) : null,
            ImportedAt = importedAt,
        };
    }

    public void MarkInterpreted(string parser, int assignmentCount, string? senderAddress, DateTimeOffset importedAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(assignmentCount);
        SenderDomain = SenderDomainOf(senderAddress) ?? SenderDomain;
        Status = MailInterpretationStatus.Interpreted;
        Parser = parser;
        AssignmentCount = assignmentCount;
        Subject = null;
        ImportedAt = importedAt;
    }

    public static string HashMessageId(MailboxMessage message)
    {
        var messageId = message.InternetMessageId?.Trim().Trim('<', '>').Trim();
        var key = string.IsNullOrEmpty(messageId) ? "source:" + message.SourceMessageId : "message-id:" + messageId;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    public static string? SenderDomainOf(string? address)
    {
        var at = address?.LastIndexOf('@') ?? -1;
        if (at < 0)
        {
            return null;
        }

        var domain = address![(at + 1)..].Trim().TrimEnd('>').ToLowerInvariant();
        return domain.Length is > 0 and <= SenderDomainMaxLength ? domain : null;
    }

    private static string? Shorten(string subject) =>
        subject.Length == 0 ? null : subject.Length <= SubjectMaxLength ? subject : subject[..SubjectMaxLength];
}

public class AssignmentMailRefEntity
{
    public Guid AssignmentId { get; set; }

    public Guid MailMessageId { get; set; }
}
