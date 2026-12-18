using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record TrynetFeedbackRequest(string? Text);

public sealed record TrynetFeedbackDto(Guid Id, string Text, string? WrittenBy, DateTimeOffset CreatedAt);

public sealed class TrynetFeedbackHandler(TrynetDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public async Task<IResult> SendAsync(TrynetFeedbackRequest request, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return Results.BadRequest("Skriv ett meddelande.");
        if (text.Length > TrynetFeedbackEntity.TextMaxLength)
            return Results.BadRequest($"Meddelandet får vara högst {TrynetFeedbackEntity.TextMaxLength} tecken.");

        var now = timeProvider.GetUtcNow();
        db.TrynetFeedback.Add(new TrynetFeedbackEntity { Id = Guid.NewGuid(), Text = text, UserId = currentUser.UserId, CreatedAt = now });

        db.Notices.Add(NoticeHandler.TrynetFeedbackNotice(currentUser.UserId, now));
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;
        var rows = await db.TrynetFeedback.AsNoTracking().OrderByDescending(f => f.CreatedAt).ToListAsync(ct);
        var names = await UserDisplayNames.LoadAsync(db, rows.Select(f => f.UserId), currentUser, ct);
        return Results.Ok(rows.Select(f => new TrynetFeedbackDto(f.Id, f.Text, UserDisplayNames.Display(f.UserId, names), f.CreatedAt)).ToList());
    }
}
