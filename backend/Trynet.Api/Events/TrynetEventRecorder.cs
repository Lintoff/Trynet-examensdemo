using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;

namespace Trynet.Api.Events;

public sealed class TrynetEventRecorder(IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<TrynetEventRecorder> logger)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(90);
    public static readonly TimeSpan WriteInterval = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan NoticeInterval = TimeSpan.FromDays(1);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    private sealed class Slot
    {
        public DateTimeOffset LastWrite = DateTimeOffset.MinValue;
        public int Skipped;
    }

    private readonly ConcurrentDictionary<string, Slot> _slots = new(StringComparer.Ordinal);
    private DateTimeOffset _lastCleanup = DateTimeOffset.MinValue;

    public async Task RecordAsync(TrynetEvent e)
    {
        if (!TrynetEventCodes.Definitions.ContainsKey(e.Code))
        {
            throw new ArgumentException($"Okänd händelsekod {e.Code}.", nameof(e));
        }

        try
        {
            e = Trim(e);
            var key = DedupeKeyOf(e);
            var now = timeProvider.GetUtcNow();
            var slot = _slots.GetOrAdd(key, _ => new Slot());
            int occurrences;
            lock (slot)
            {
                if (now - slot.LastWrite < WriteInterval)
                {
                    slot.Skipped++;
                    return;
                }

                occurrences = 1 + slot.Skipped;
                slot.Skipped = 0;
                slot.LastWrite = now;
            }

            PruneSlots(now);
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrynetDbContext>();
            await WriteAsync(db, e, key, occurrences, now);
            await CleanupAsync(db, now);
        }
        catch (Exception ex)
        {

            logger.LogInformation("Händelsen {Code} kunde inte sparas ({ErrorType}).", e.Code, ex.GetType().Name);
        }
    }

    public void RecordInBackground(TrynetEvent e)
    {
        if (!TrynetEventCodes.Definitions.ContainsKey(e.Code))
        {
            throw new ArgumentException($"Okänd händelsekod {e.Code}.", nameof(e));
        }

        _ = Task.Run(() => RecordAsync(e));
    }

    private async Task WriteAsync(TrynetDbContext db, TrynetEvent e, string key, int occurrences, DateTimeOffset now)
    {
        for (var attempt = 0; ; attempt++)
        {
            var row = await db.TrynetEvents.SingleOrDefaultAsync(x => x.DedupeKey == key);
            var notify = false;
            if (row is null)
            {
                row = new TrynetEventEntity
                {
                    Id = Guid.NewGuid(), Code = e.Code, Source = e.Source, HttpStatus = e.HttpStatus, Reason = e.Reason,
                    AssignmentId = e.AssignmentId, MailMessageId = e.MailMessageId, ConsultantId = e.ConsultantId,
                    AdUrl = e.AdUrl, Host = e.Host, Route = e.Route, Function = e.Function, Number = e.Number,
                    Count = occurrences, FirstSeenAt = now, LastSeenAt = now, State = TrynetEventStates.New, DedupeKey = key,
                };
                db.TrynetEvents.Add(row);
                notify = true;
            }
            else
            {
                row.Count += occurrences;
                row.LastSeenAt = now;
                row.Number = e.Number ?? row.Number;
                if (row.State == TrynetEventStates.Resolved)
                {

                    row.State = TrynetEventStates.New;
                    row.StateChangedBy = null;
                    row.StateChangedAt = null;
                    row.FirstSeenAt = now;
                    row.Count = occurrences;
                    notify = true;
                }
            }

            if (notify && !await HasRecentNoticeAsync(db, e.Code, e.Source, now))
            {
                db.Notices.Add(new NoticeEntity
                {
                    Id = Guid.NewGuid(), Kind = NoticeKinds.Event, Audience = NoticeAudiences.SuperAdmin,
                    EventId = row.Id, PublishAt = now, CreatedAt = now,
                });
            }

            try
            {
                await db.SaveChangesAsync();
                return;
            }
            catch (DbUpdateException) when (attempt == 0)
            {

                db.ChangeTracker.Clear();
            }
        }
    }

    private static Task<bool> HasRecentNoticeAsync(TrynetDbContext db, string code, string? source, DateTimeOffset now)
    {
        var since = now - NoticeInterval;
        return db.Notices.Where(n => n.Kind == NoticeKinds.Event && n.CreatedAt > since && n.EventId != null)
            .Join(db.TrynetEvents, n => n.EventId, ev => (Guid?)ev.Id, (n, ev) => ev)
            .AnyAsync(ev => ev.Code == code && ev.Source == source);
    }

    private async Task CleanupAsync(TrynetDbContext db, DateTimeOffset now)
    {
        if (now - _lastCleanup < CleanupInterval) return;
        _lastCleanup = now;
        var limit = now - Retention;
        var old = await db.TrynetEvents.Where(x => x.LastSeenAt < limit).ToListAsync();
        if (old.Count == 0) return;
        db.TrynetEvents.RemoveRange(old);
        await db.SaveChangesAsync();
    }

    private void PruneSlots(DateTimeOffset now)
    {
        if (_slots.Count < 1000) return;
        foreach (var (key, slot) in _slots)
        {
            if (now - slot.LastWrite > WriteInterval && slot.Skipped == 0) _slots.TryRemove(key, out _);
        }
    }

    private static TrynetEvent Trim(TrynetEvent e) => e with
    {
        Source = Cut(e.Source), Reason = Cut(e.Reason), Host = Cut(e.Host), Route = Cut(e.Route), Function = Cut(e.Function),
        ConsultantId = Cut(e.ConsultantId),
        AdUrl = e.AdUrl is { Length: > TrynetEventEntity.UrlMaxLength } ? null : e.AdUrl,
    };

    private static string? Cut(string? value) =>
        value is null ? null : value.Length <= TrynetEventEntity.ShortMaxLength ? value : value[..TrynetEventEntity.ShortMaxLength];

    public static string DedupeKeyOf(TrynetEvent e)
    {
        var parts = string.Join('\u001f', e.Code, e.Source, e.HttpStatus, e.Reason, e.AssignmentId, e.MailMessageId,
            e.ConsultantId, e.AdUrl, e.Host, e.Route, e.Function);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parts)));
    }
}
