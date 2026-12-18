using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record SavedSearchDto(Guid Id, string? Name, JsonElement Query, DateTimeOffset CreatedAt);

public sealed record SaveSearchRequest(string? Name, JsonElement Query);

public sealed class SavedSearchesHandler(TrynetDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{

    private static readonly string[] AdminOnlyKeys = ["candidate", "includeSubcontractors"];

    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var rows = await db.SavedSearches.AsNoTracking()
            .Where(s => s.UserId == currentUser.UserId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);
        return Results.Ok(rows.Select(ToDto).ToList());
    }

    public async Task<IResult> CreateAsync(SaveSearchRequest request, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;

        var name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        if (name is { Length: > SavedSearchEntity.NameMaxLength })
        {
            return Results.BadRequest(new { error = $"Namnet får vara högst {SavedSearchEntity.NameMaxLength} tecken." });
        }

        if (request.Query.ValueKind != JsonValueKind.Object)
        {
            return Results.BadRequest(new { error = "Sökningen saknas." });
        }

        var query = JsonNode.Parse(request.Query.GetRawText())!.AsObject();
        if (AdminAuthorization.Check(currentUser) is not null)
        {
            foreach (var key in AdminOnlyKeys) query.Remove(key);
        }

        var text = query.ToJsonString();
        if (text.Length > SavedSearchEntity.QueryMaxLength)
        {
            return Results.BadRequest(new { error = "Sökningen är för stor för att sparas." });
        }

        var count = await db.SavedSearches.CountAsync(s => s.UserId == currentUser.UserId, ct);
        if (count >= SavedSearchEntity.MaxPerUser)
        {
            return Results.Conflict(new { error = $"Du kan spara högst {SavedSearchEntity.MaxPerUser} sökningar. Ta bort någon först." });
        }

        var entity = new SavedSearchEntity
        {
            Id = Guid.NewGuid(), UserId = currentUser.UserId, Name = name, Query = text, CreatedAt = timeProvider.GetUtcNow(),
        };
        db.SavedSearches.Add(entity);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/saved-searches/{entity.Id}", ToDto(entity));
    }

    public async Task<IResult> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var row = await db.SavedSearches.SingleOrDefaultAsync(s => s.Id == id && s.UserId == currentUser.UserId, ct);
        if (row is null) return Results.NotFound();
        db.SavedSearches.Remove(row);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static SavedSearchDto ToDto(SavedSearchEntity s)
    {
        using var doc = JsonDocument.Parse(s.Query);
        return new SavedSearchDto(s.Id, s.Name, doc.RootElement.Clone(), s.CreatedAt);
    }
}
