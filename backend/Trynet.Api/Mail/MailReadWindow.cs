using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;

namespace Trynet.Api.Mail;

public static class MailReadWindow
{
    public static readonly TimeSpan FirstReadLookback = TimeSpan.FromDays(14);

    public static readonly TimeSpan Overlap = TimeSpan.FromHours(1);

    public static readonly TimeSpan RetryNotInterpretedWithin = TimeSpan.FromDays(14);

    public static DateTimeOffset ReceivedFrom(DateTimeOffset? latestReceivedAt, DateTimeOffset now) =>
        latestReceivedAt is { } latest ? latest - Overlap : now - FirstReadLookback;

    public static async Task<DateTimeOffset> ReceivedFromAsync(
        TrynetDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var latest = await db.MailMessages.MaxAsync(m => (DateTimeOffset?)m.ReceivedAt, ct);
        return ReceivedFrom(latest, now);
    }
}
