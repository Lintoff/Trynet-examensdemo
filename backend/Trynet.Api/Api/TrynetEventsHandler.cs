using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Events;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record TrynetEventAssignmentDto(Guid Id, string Title);
public sealed record TrynetEventMailDto(string? Subject, string? SenderDomain, DateTimeOffset ReceivedAt);
public sealed record TrynetEventProfileDto(string ConsultantId, string Name, bool IsSubcontractor);

public sealed record TrynetEventDto(
    Guid Id, string Code, string Category, string Level, string Title, string? Source, int? HttpStatus,
    int Count, DateTimeOffset FirstSeenAt, DateTimeOffset LastSeenAt, string State, string? StateChangedBy,
    DateTimeOffset? StateChangedAt, TrynetEventAssignmentDto? Assignment, TrynetEventMailDto? Mail,
    TrynetEventProfileDto? Profile, string? AdUrl);

public sealed record TrynetEventsDto(IReadOnlyList<TrynetEventDto> Items, int NewCount, IReadOnlyDictionary<string, int> OpenCounts);

public sealed record TrynetEventStateRequest(string? State);

public sealed class TrynetEventsHandler(TrynetDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public const int MaxItems = 500;
    public const string StateOpen = "open";
    public const string StateAll = "all";

    public async Task<IResult> ListAsync(string? category, string? state, CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;

        var rows = await db.TrynetEvents.AsNoTracking().ToListAsync(ct);
        var open = rows.Where(r => r.State != TrynetEventStates.Resolved).ToList();
        var openCounts = TrynetEventCategories.All.ToDictionary(c => c, c => open.Count(r => CategoryOf(r) == c));
        var newCount = rows.Count(r => r.State == TrynetEventStates.New);

        var filtered = rows
            .Where(r => state switch
            {
                TrynetEventStates.Resolved => r.State == TrynetEventStates.Resolved,
                StateAll => true,
                _ => r.State != TrynetEventStates.Resolved,
            })
            .Where(r => string.IsNullOrEmpty(category) || CategoryOf(r) == category)
            .OrderByDescending(r => r.LastSeenAt)
            .Take(MaxItems)
            .ToList();

        var adUrls = filtered.Where(r => r.AdUrl != null && r.AssignmentId == null).Select(r => r.AdUrl!).Distinct().ToList();
        var assignmentIds = filtered.Where(r => r.AssignmentId != null).Select(r => r.AssignmentId!.Value).Distinct().ToList();
        var assignments = await db.Assignments.AsNoTracking()
            .Where(a => assignmentIds.Contains(a.Id) || (a.Url != null && adUrls.Contains(a.Url)))
            .Select(a => new { a.Id, a.Title, a.Url }).ToListAsync(ct);
        var byId = assignments.ToDictionary(a => a.Id);
        var byUrl = assignments.Where(a => a.Url != null).GroupBy(a => a.Url!).ToDictionary(g => g.Key, g => g.First());

        var mailIds = filtered.Where(r => r.MailMessageId != null).Select(r => r.MailMessageId!.Value).Distinct().ToList();
        var mails = await db.MailMessages.AsNoTracking().Where(m => mailIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => new TrynetEventMailDto(m.Subject, m.SenderDomain, m.ReceivedAt), ct);

        var consultantIds = filtered.Where(r => r.ConsultantId != null).Select(r => r.ConsultantId!).Distinct().ToList();
        var profiles = await db.CandidateProfiles.AsNoTracking().Where(p => consultantIds.Contains(p.ConsultantId))
            .ToDictionaryAsync(p => p.ConsultantId, p => new TrynetEventProfileDto(p.ConsultantId, p.Name, p.IsSubcontractor), ct);

        var names = await UserDisplayNames.LoadAsync(db, filtered.Select(r => r.StateChangedBy), currentUser, ct);

        var items = filtered.Select(r =>
        {
            var assignment = r.AssignmentId is { } aid ? byId.GetValueOrDefault(aid)
                : r.AdUrl is { } url ? byUrl.GetValueOrDefault(url) : null;
            var mail = r.MailMessageId is { } mid ? mails.GetValueOrDefault(mid) : null;
            var definition = TrynetEventCodes.Definitions.GetValueOrDefault(r.Code);
            return new TrynetEventDto(
                r.Id, r.Code, CategoryOf(r), definition?.Level == LogLevel.Error ? "error" : "warning",
                TrynetEventTexts.Title(r, mail?.SenderDomain), r.Source is null ? null : TrynetEventTexts.SourceLabel(r.Source),
                r.HttpStatus, r.Count, r.FirstSeenAt, r.LastSeenAt, r.State,
                r.StateChangedBy is null ? null : UserDisplayNames.Display(r.StateChangedBy, names), r.StateChangedAt,
                assignment is null ? null : new TrynetEventAssignmentDto(assignment.Id, assignment.Title),
                mail,
                r.ConsultantId is { } cid ? profiles.GetValueOrDefault(cid) : null,
                r.AdUrl);
        }).ToList();

        return Results.Ok(new TrynetEventsDto(items, newCount, openCounts));
    }

    public async Task<IResult> SetStateAsync(Guid id, TrynetEventStateRequest request, CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;
        if (!TrynetEventStates.IsValid(request.State)) return Results.BadRequest("Välj ny, sedd eller åtgärdad.");

        var row = await db.TrynetEvents.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (row is null) return Results.NotFound();

        row.State = request.State!;
        row.StateChangedBy = request.State == TrynetEventStates.New ? null : currentUser.UserId;
        row.StateChangedAt = request.State == TrynetEventStates.New ? null : timeProvider.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static string CategoryOf(TrynetEventEntity row) =>
        TrynetEventCodes.Definitions.GetValueOrDefault(row.Code)?.Category ?? TrynetEventCategories.Other;
}
