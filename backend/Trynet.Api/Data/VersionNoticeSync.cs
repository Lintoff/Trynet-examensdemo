using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trynet.Api.Events;

namespace Trynet.Api.Data;

public static class VersionNoticeSync
{
    private sealed record VersionFile(string? Version, string? Date, string? Text);

    public static async Task SyncAsync(TrynetDbContext db, string versionJsonPath, DateTimeOffset now, ILogger logger, CancellationToken ct,
        TrynetEventRecorder? events = null)
    {
        VersionFile? file;
        try
        {
            file = JsonSerializer.Deserialize<VersionFile>(await File.ReadAllTextAsync(versionJsonPath, ct),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.VersionUnreadable), null,
                "version.json kunde inte läsas; ingen ny versionsnotis.");
            return;
        }

        var version = file?.Version?.Trim();
        if (string.IsNullOrEmpty(version) || version.Length > NoticeEntity.VersionMaxLength || string.IsNullOrWhiteSpace(file!.Text))
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.VersionIncomplete), null,
                "version.json saknar version eller text; ingen ny versionsnotis.");
            return;
        }

        var text = file.Text.Trim();
        if (text.Length > NoticeEntity.TextMaxLength) text = text[..NoticeEntity.TextMaxLength];
        DateOnly? date = DateOnly.TryParseExact(file.Date, "yyyy-MM-dd", out var parsed) ? parsed : null;

        var existing = await db.Notices.SingleOrDefaultAsync(n => n.Kind == NoticeKinds.Version && n.Version == version, ct);
        if (existing is null)
        {
            db.Notices.Add(new NoticeEntity
            {
                Id = Guid.NewGuid(), Kind = NoticeKinds.Version, Audience = NoticeAudiences.All, Version = version,
                VersionDate = date, Text = text, PublishAt = now, CreatedAt = now,
            });
        }
        else if (existing.Text != text || existing.VersionDate != date)
        {
            existing.Text = text;
            existing.VersionDate = date;
        }
        else
        {
            return;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {

            db.ChangeTracker.Clear();
        }
    }
}
