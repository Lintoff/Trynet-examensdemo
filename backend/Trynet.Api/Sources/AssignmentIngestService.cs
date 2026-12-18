using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Matching;
using Trynet.Api.Events;

namespace Trynet.Api.Sources;

public sealed class AssignmentIngestService(
    TrynetDbContext db, ILogger<AssignmentIngestService> logger, AssignmentSnapshotCache? snapshots = null,
    TrynetEventRecorder? events = null)
{

    internal void NotifyCommitted() => snapshots?.MarkChanged();

    public async Task<FetchResult> IngestAsync(
        AssignmentSource source, IReadOnlyList<FetchedAssignment> fetched, CancellationToken ct)
    {
        if (fetched.Count == 0)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.SourceZeroResults) { Source = source.ToString() }, null,
                "Källan {Source} gav noll träffar", source);
        }

        var existing = await db.Assignments
            .Where(a => a.Source == source)
            .ToDictionaryAsync(a => a.SourceRef, ct);

        var now = DateTimeOffset.UtcNow;
        var created = 0;
        var updated = 0;

        foreach (var item in fetched)
        {
            var (sourceRef, kind) = Assignment.ComputeSourceRef(
                source, item.NativeId, item.Url, item.Title, item.Location);

            if (existing.TryGetValue(sourceRef, out var assignment))
            {
                assignment.Title = item.Title;
                if (item.MailBroker is not null) assignment.MailBroker = item.MailBroker;
                assignment.Url = item.Url;
                assignment.PublishedAt = item.PublishedAt;

                if (item.DetailsFetched)
                {
                    assignment.Company = item.Company;
                    assignment.Description = item.Description;
                    assignment.Location = item.Location;
                }

                assignment.LastSeenAt = now;
                assignment.UpdatedAt = now;
                updated++;
            }
            else
            {
                db.Assignments.Add(new Assignment
                {
                    Id = Guid.NewGuid(),
                    Source = source,
                    SourceRef = sourceRef,
                    SourceRefKind = kind,
                    Url = item.Url,
                    Title = item.Title,
                    MailBroker = item.MailBroker,
                    Company = item.Company,
                    Description = item.Description,
                    Location = item.Location,
                    PublishedAt = item.PublishedAt,
                    FirstSeenAt = now,
                    LastSeenAt = now,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
                created++;
            }
        }

        await db.SaveChangesAsync(ct);

        snapshots?.MarkChanged();
        return new FetchResult(source, fetched.Count, created, updated);
    }
}
