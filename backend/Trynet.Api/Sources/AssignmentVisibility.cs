using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trynet.Api.Data;

namespace Trynet.Api.Sources;

public sealed class AssignmentVisibility(
    TrynetDbContext db, IOptions<AssignmentVisibilityOptions> options, TimeProvider timeProvider)
{
    public static bool IsHidden(
        DateTimeOffset lastSeenAt, DateTimeOffset? sourceLatestSuccess, DateTimeOffset now, TimeSpan hideUnseenAfter) =>
        lastSeenAt < now - hideUnseenAfter
        && sourceLatestSuccess is { } latest
        && lastSeenAt < latest;

    public static bool IsMailHidden(DateTimeOffset latestMailReceivedAt, DateTimeOffset now, TimeSpan hideMailAfter) =>
        latestMailReceivedAt < now - hideMailAfter;

    public static bool IsManualHidden(DateTimeOffset addedAt, DateTimeOffset now, TimeSpan hideManualAfter) =>
        addedAt < now - hideManualAfter;

    public async Task<Func<Guid, AssignmentSource, DateTimeOffset, bool>> LoadAsync(CancellationToken ct)
    {
        var latestBySource = await db.Assignments
            .GroupBy(a => a.Source)
            .Select(g => new { Source = g.Key, Latest = g.Max(a => a.LastSeenAt) })
            .ToDictionaryAsync(x => x.Source, x => x.Latest, ct);
        var latestMailByAssignment = await db.AssignmentMailRefs
            .Join(db.MailMessages, r => r.MailMessageId, m => m.Id, (r, m) => new { r.AssignmentId, m.ReceivedAt })
            .GroupBy(x => x.AssignmentId)
            .Select(g => new { AssignmentId = g.Key, Latest = g.Max(x => x.ReceivedAt) })
            .ToDictionaryAsync(x => x.AssignmentId, x => x.Latest, ct);
        var now = timeProvider.GetUtcNow();
        var hideUnseenAfter = options.Value.HideUnseenAfter;
        var hideMailAfter = options.Value.HideMailAfter;
        var hideManualAfter = options.Value.HideManualAfter;

        return (id, source, lastSeenAt) => source == AssignmentSource.Manual
            ? IsManualHidden(lastSeenAt, now, hideManualAfter)
            : latestMailByAssignment.TryGetValue(id, out var latestMail)
                ? IsMailHidden(latestMail, now, hideMailAfter)
                : IsHidden(lastSeenAt, latestBySource.TryGetValue(source, out var latest) ? latest : null, now, hideUnseenAfter);
    }
}
