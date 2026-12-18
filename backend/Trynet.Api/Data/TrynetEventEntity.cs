namespace Trynet.Api.Data;

public static class TrynetEventStates
{
    public const string New = "new";
    public const string Seen = "seen";
    public const string Resolved = "resolved";

    public static bool IsValid(string? state) => state is New or Seen or Resolved;
}

public class TrynetEventEntity
{
    public const int CodeMaxLength = 64;
    public const int ShortMaxLength = 100;
    public const int UrlMaxLength = 2000;
    public const int DedupeKeyMaxLength = 64;

    public Guid Id { get; set; }

    public required string Code { get; set; }

    public string? Source { get; set; }

    public int? HttpStatus { get; set; }

    public string? Reason { get; set; }

    public Guid? AssignmentId { get; set; }

    public Guid? MailMessageId { get; set; }

    public string? ConsultantId { get; set; }

    public string? AdUrl { get; set; }

    public string? Host { get; set; }

    public string? Route { get; set; }

    public string? Function { get; set; }

    public int? Number { get; set; }

    public int Count { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }

    public required string State { get; set; }

    public string? StateChangedBy { get; set; }
    public DateTimeOffset? StateChangedAt { get; set; }

    public required string DedupeKey { get; set; }
}
