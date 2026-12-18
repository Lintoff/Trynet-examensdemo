using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record SaveNoticeRequest(string? Text, DateTimeOffset? PublishAt = null);

public sealed record NoticeHistoryDto(Guid Id, string Kind, string? Version, DateOnly? VersionDate, string Text,
    DateTimeOffset PublishAt, bool IsPlanned, string? CreatedByName, bool CanEdit, bool CanDelete);

public sealed class NoticeAdminHandler(TrynetDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;
        var now = timeProvider.GetUtcNow();
        var notices = await db.Notices.AsNoTracking()
            .Where(n => n.Kind == NoticeKinds.Version || n.Kind == NoticeKinds.Broadcast)
            .OrderByDescending(n => n.PublishAt).ToListAsync(ct);
        var names = await UserDisplayNames.LoadAsync(db, notices.Select(n => n.CreatedBy), currentUser, ct);
        return Results.Ok(notices.Select(n =>
        {
            var broadcast = n.Kind == NoticeKinds.Broadcast;
            var planned = n.PublishAt > now;
            return new NoticeHistoryDto(n.Id, n.Kind, n.Version, n.VersionDate, n.Text ?? "", n.PublishAt, planned,
                broadcast ? UserDisplayNames.Display(n.CreatedBy, names) : null, broadcast && planned, broadcast);
        }).ToList());
    }

    public async Task<IResult> CreateAsync(SaveNoticeRequest request, CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;
        if (Validate(request, out var text) is { } invalid) return invalid;
        var now = timeProvider.GetUtcNow();
        var notice = new NoticeEntity
        {
            Id = Guid.NewGuid(), Kind = NoticeKinds.Broadcast, Audience = NoticeAudiences.All, Text = text,
            PublishAt = PublishAt(request, now), CreatedAt = now, CreatedBy = currentUser.UserId,
        };
        db.Notices.Add(notice);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/admin/notices/{notice.Id}", new { notice.Id, notice.PublishAt });
    }

    public async Task<IResult> UpdateAsync(Guid id, SaveNoticeRequest request, CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;
        var notice = await Find(id, ct);
        if (notice is null) return Results.NotFound();
        var now = timeProvider.GetUtcNow();
        if (notice.Kind == NoticeKinds.Version) return VersionLocked();
        if (notice.PublishAt <= now)
            return Results.Conflict(new { code = "notice-shown", message = "Notisen har redan visats och kan inte ändras. Du kan ta bort den." });
        if (Validate(request, out var text) is { } invalid) return invalid;
        notice.Text = text;
        notice.PublishAt = PublishAt(request, now);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    public async Task<IResult> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;
        var notice = await Find(id, ct);
        if (notice is null) return Results.NotFound();
        if (notice.Kind == NoticeKinds.Version) return VersionLocked();
        db.Notices.Remove(notice);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { /* Redan borttagen: resultatet är detsamma. */ }
        return Results.NoContent();
    }

    private Task<NoticeEntity?> Find(Guid id, CancellationToken ct) =>
        db.Notices.SingleOrDefaultAsync(n => n.Id == id && (n.Kind == NoticeKinds.Version || n.Kind == NoticeKinds.Broadcast), ct);

    private static IResult? Validate(SaveNoticeRequest request, out string text)
    {
        text = request.Text?.Trim() ?? "";
        if (text.Length == 0) return Results.BadRequest("Skriv en text till notisen.");
        if (text.Length > NoticeEntity.TextMaxLength) return Results.BadRequest($"Notisen får vara högst {NoticeEntity.TextMaxLength} tecken.");
        return null;
    }

    private static DateTimeOffset PublishAt(SaveNoticeRequest request, DateTimeOffset now) =>
        request.PublishAt is { } at && at.ToUniversalTime() > now ? at.ToUniversalTime() : now;

    private static IResult VersionLocked() => Results.Conflict(new
    {
        code = "notice-version", message = "Versionsnotiser ändras bara i version.json inför en deploy."
    });
}
