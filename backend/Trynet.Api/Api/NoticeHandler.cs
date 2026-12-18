using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Events;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record NoticeItemDto(Guid Id, string Kind, DateTimeOffset PublishAt, bool IsNew,
    string? Version = null, DateOnly? VersionDate = null, string? Text = null,
    string? ActorName = null, string? AssignmentTitle = null,
    string? ConsultantId = null, string? ProfileName = null, bool ProfileCreated = false,
    bool IsSubcontractor = false, int? AssignmentCount = null, string? EventTitle = null, int? EventMore = null);

public sealed record NoticesDto(NoticeItemDto? CurrentVersion, IReadOnlyList<NoticeItemDto> Items, bool HasUnread,
    IReadOnlyList<NoticeItemDto> PreviousVersions);

public sealed class NoticeHandler(TrynetDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{

    public const int ListLength = 10;

    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var userId = currentUser.UserId;
        var now = timeProvider.GetUtcNow();
        var lastOpened = (await db.NoticeReads.AsNoTracking().SingleOrDefaultAsync(r => r.UserId == userId, ct))?.LastOpenedAt;

        var visible = Visible(now);
        var versions = await visible.Where(n => n.Kind == NoticeKinds.Version)
            .OrderByDescending(n => n.PublishAt).ToListAsync(ct);
        var current = versions.FirstOrDefault();
        var items = await visible.Where(n => n.Kind != NoticeKinds.Version)
            .OrderByDescending(n => n.PublishAt).Take(ListLength).ToListAsync(ct);
        var hasUnread = await visible.AnyAsync(n => (lastOpened == null || n.PublishAt > lastOpened) && n.CreatedBy != userId, ct);

        var analysisIds = items.Where(n => n.AnalysisId != null).Select(n => n.AnalysisId!.Value).Distinct().ToList();
        var titles = await db.AiAnalyses.AsNoTracking().Where(a => analysisIds.Contains(a.Id))
            .Join(db.Assignments.AsNoTracking(), a => a.AssignmentId, s => s.Id, (a, s) => new { a.Id, s.Title })
            .ToDictionaryAsync(x => x.Id, x => x.Title, ct);
        var profileIds = items.Where(n => n.CandidateProfileId != null).Select(n => n.CandidateProfileId!.Value).Distinct().ToList();
        var profiles = await db.CandidateProfiles.AsNoTracking().Where(p => profileIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => new { p.ConsultantId, p.Name, p.IsSubcontractor }, ct);
        var names = await UserDisplayNames.LoadAsync(db, items.Select(n => n.CreatedBy), currentUser, ct);

        var eventIds = items.Where(n => n.Kind == NoticeKinds.Event && n.EventId != null).Select(n => n.EventId!.Value).Distinct().ToList();
        var events = await db.TrynetEvents.AsNoTracking().Where(e => eventIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        var eventMailIds = events.Values.Where(e => e.MailMessageId != null).Select(e => e.MailMessageId!.Value).ToList();
        var eventMailDomains = await db.MailMessages.AsNoTracking()
            .Where(m => eventMailIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.SenderDomain, ct);
        var eventMore = new Dictionary<Guid, int>();
        foreach (var notice in items.Where(n => n.Kind == NoticeKinds.Event && n.EventId is { } id && events.ContainsKey(id)))
        {
            var ev = events[notice.EventId!.Value];
            eventMore[notice.Id] = await db.TrynetEvents.CountAsync(e => e.Id != ev.Id && e.Code == ev.Code && e.Source == ev.Source
                && e.FirstSeenAt >= notice.CreatedAt, ct);
        }

        NoticeItemDto ToDto(NoticeEntity n)
        {
            var isNew = (lastOpened == null || n.PublishAt > lastOpened) && n.CreatedBy != userId;
            var profile = n.CandidateProfileId is { } pid ? profiles.GetValueOrDefault(pid) : null;
            return n.Kind switch
            {
                NoticeKinds.Comment => new(n.Id, n.Kind, n.PublishAt, isNew,
                    ActorName: UserDisplayNames.Display(n.CreatedBy, names),
                    AssignmentTitle: n.AnalysisId is { } aid ? titles.GetValueOrDefault(aid) : null),
                NoticeKinds.TrynetFeedback => new(n.Id, n.Kind, n.PublishAt, isNew,
                    ActorName: UserDisplayNames.Display(n.CreatedBy, names)),
                NoticeKinds.OwnProfile => new(n.Id, n.Kind, n.PublishAt, isNew,
                    ConsultantId: profile?.ConsultantId, ProfileName: profile?.Name, ProfileCreated: n.ProfileCreated),
                NoticeKinds.Recommended => new(n.Id, n.Kind, n.PublishAt, isNew,
                    ConsultantId: profile?.ConsultantId, ProfileName: profile?.Name,
                    IsSubcontractor: profile?.IsSubcontractor ?? false, AssignmentCount: n.AssignmentCount),
                NoticeKinds.Event => new(n.Id, n.Kind, n.PublishAt, isNew,
                    EventTitle: n.EventId is { } eid && events.TryGetValue(eid, out var ev)
                        ? TrynetEventTexts.Title(ev, ev.MailMessageId is { } mid ? eventMailDomains.GetValueOrDefault(mid) : null)
                        : "En händelse som inte längre finns kvar.",
                    EventMore: eventMore.GetValueOrDefault(n.Id)),
                _ => new(n.Id, n.Kind, n.PublishAt, isNew, n.Version, n.VersionDate, n.Text),
            };
        }

        return Results.Ok(new NoticesDto(current is null ? null : ToDto(current), items.Select(ToDto).ToList(), hasUnread,
            versions.Skip(1).Select(ToDto).ToList()));
    }

    public async Task<IResult> MarkReadAsync(CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var now = timeProvider.GetUtcNow();
        for (var attempt = 0; ; attempt++)
        {
            var row = await db.NoticeReads.SingleOrDefaultAsync(r => r.UserId == currentUser.UserId, ct);
            if (row is null) db.NoticeReads.Add(new NoticeReadEntity { UserId = currentUser.UserId, LastOpenedAt = now });
            else row.LastOpenedAt = now;
            try
            {
                await db.SaveChangesAsync(ct);
                return Results.NoContent();
            }
            catch (DbUpdateException) when (attempt == 0)
            {

                db.ChangeTracker.Clear();
            }
        }
    }

    private IQueryable<NoticeEntity> Visible(DateTimeOffset now)
    {
        var admin = AdminAuthorization.Check(currentUser) is null;
        var superAdmin = SuperAdminAuthorization.Check(currentUser) is null;
        return db.Notices.AsNoTracking()
            .Where(n => n.PublishAt <= now && (n.Audience == NoticeAudiences.All
                || (admin && n.Audience == NoticeAudiences.Admin)
                || (superAdmin && n.Audience == NoticeAudiences.SuperAdmin)));
    }

    public static NoticeEntity CommentNotice(Guid analysisId, string userId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), Kind = NoticeKinds.Comment, Audience = NoticeAudiences.SuperAdmin,
        AnalysisId = analysisId, CreatedBy = userId, PublishAt = now, CreatedAt = now,
    };

    public static NoticeEntity TrynetFeedbackNotice(string userId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), Kind = NoticeKinds.TrynetFeedback, Audience = NoticeAudiences.SuperAdmin,
        CreatedBy = userId, PublishAt = now, CreatedAt = now,
    };

    public static NoticeEntity RecommendedNotice(Guid profileId, int assignmentCount, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), Kind = NoticeKinds.Recommended, Audience = NoticeAudiences.Admin,
        CandidateProfileId = profileId, AssignmentCount = assignmentCount, CreatedBy = null, PublishAt = now, CreatedAt = now,
    };

    public static NoticeEntity OwnProfileNotice(Guid profileId, bool created, string userId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), Kind = NoticeKinds.OwnProfile, Audience = NoticeAudiences.SuperAdmin,
        CandidateProfileId = profileId, ProfileCreated = created, CreatedBy = userId, PublishAt = now, CreatedAt = now,
    };
}
