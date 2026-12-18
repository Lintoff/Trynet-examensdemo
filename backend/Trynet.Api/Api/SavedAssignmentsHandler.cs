using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;
using Trynet.Api.Sources;

namespace Trynet.Api.Api;

public sealed record SavedAssignmentDto(AssignmentDto Assignment, bool IsHidden, DateTimeOffset SavedAt);

public sealed class SavedAssignmentsHandler(
    TrynetDbContext db,
    ICurrentUser currentUser,
    AssignmentSnapshotCache snapshots,
    AssignmentVisibility visibility,
    TimeProvider timeProvider)
{
    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (UserIdOrNull() is not { } userId)
        {
            return Results.Unauthorized();
        }

        var isHidden = await visibility.LoadAsync(ct);
        var savedAt = await db.SavedAssignments
            .Where(s => s.UserId == userId)
            .ToDictionaryAsync(s => s.AssignmentId, s => s.SavedAt, ct);

        var snapshot = await snapshots.GetAsync(db, ct);
        var assignments = savedAt.Keys
            .Where(snapshot.ById.ContainsKey)
            .Select(id => snapshot.ById[id].Dto)
            .ToList();

        return Results.Ok(assignments
            .Select(a => new SavedAssignmentDto(
                a,
                isHidden(a.Id, a.Source, a.LastSeenAt),
                savedAt[a.Id]))
            .OrderByDescending(s => s.SavedAt)
            .ToList());
    }

    public async Task<IResult> SaveAsync(Guid assignmentId, CancellationToken ct)
    {
        if (UserIdOrNull() is not { } userId)
        {
            return Results.Unauthorized();
        }

        if (!await db.Assignments.AnyAsync(a => a.Id == assignmentId, ct))
        {
            return Results.NotFound();
        }

        if (await db.SavedAssignments.AnyAsync(s => s.UserId == userId && s.AssignmentId == assignmentId, ct))
        {
            return Results.NoContent();
        }

        db.SavedAssignments.Add(new SavedAssignmentEntity
        {
            UserId = userId, AssignmentId = assignmentId, SavedAt = timeProvider.GetUtcNow(),
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {

            if (!await IsSavedAsync(userId, assignmentId, ct))
            {
                throw;
            }
        }

        return Results.NoContent();
    }

    public async Task<IResult> RemoveAsync(Guid assignmentId, CancellationToken ct)
    {
        if (UserIdOrNull() is not { } userId)
        {
            return Results.Unauthorized();
        }

        var saved = await db.SavedAssignments.FindAsync([userId, assignmentId], ct);
        if (saved is not null)
        {
            db.SavedAssignments.Remove(saved);
            await db.SaveChangesAsync(ct);
        }

        return Results.NoContent();
    }

    private string? UserIdOrNull()
    {
        var userId = currentUser.UserId;
        return string.IsNullOrWhiteSpace(userId) || userId.Length > SavedAssignmentEntity.UserIdMaxLength ? null : userId;
    }

    private async Task<bool> IsSavedAsync(string userId, Guid assignmentId, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return await db.SavedAssignments.AnyAsync(s => s.UserId == userId && s.AssignmentId == assignmentId, ct);
    }
}
