using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Sources;
using Trynet.Api.Sources.Manual;

namespace Trynet.Api.Api;

public sealed class ManualAssignmentHandler(
    TrynetDbContext db,
    AdPageReader reader,
    AssignmentIngestService ingest,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public const int MaxTitleLength = 300;
    public const int MaxTextLength = 50_000;

    public async Task<IResult> HandleAsync(AddAssignmentRequest request, CancellationToken ct)
    {
        var denied = UserAuthorization.Check(currentUser);
        if (denied is not null)
        {
            return denied;
        }

        if (!PublicUrlGuard.TryParse(request.Url, out var url, out var urlError))
        {
            return Error(StatusCodes.Status400BadRequest, "invalid-url", urlError);
        }

        var key = Key(url);
        var duplicate = await FindByKeyAsync(key, ct);
        if (duplicate is not null)
        {
            return Error(StatusCodes.Status409Conflict, "duplicate", "Uppdraget finns redan.", duplicate.Title, duplicate.Source);
        }

        string title;
        string text;
        AdPage? page = null;
        if (request.Text is not null)
        {
            title = request.Title?.Trim() ?? "";
            text = request.Text.Trim();
            if (title.Length == 0 || text.Length == 0)
            {
                return Error(StatusCodes.Status400BadRequest, "invalid-text", "Skriv både titel och annonstext.");
            }

            if (title.Length > MaxTitleLength || text.Length > MaxTextLength)
            {
                return Error(StatusCodes.Status400BadRequest, "invalid-text",
                    $"Titeln får vara högst {MaxTitleLength} tecken och annonsen högst {MaxTextLength} tecken.");
            }
        }
        else if (ForbiddenSources.IsForbidden(url))
        {
            return Error(StatusCodes.Status422UnprocessableEntity, "unreadable",
                "Trynet hämtar inte annonser från den här sajten. Klistra in annonsen nedan.");
        }
        else
        {
            page = await reader.ReadAsync(url, ct);
            if (!page.Readable)
            {
                return Error(StatusCodes.Status422UnprocessableEntity, "unreadable",
                    "Trynet kunde inte läsa annonsen. Klistra in den nedan.", Shorten(page.Title));
            }

            title = Shorten(page.Title)!;
            text = page.Text!;
        }

        await ingest.IngestAsync(AssignmentSource.Manual,
        [
            new FetchedAssignment(
                NativeId: key,
                Url: url.ToString(),
                Title: title,
                Company: null,
                Description: text,
                Location: page?.Location,
                PublishedAt: page?.PublishedAt ?? timeProvider.GetUtcNow(),
                DetailsFetched: true),
        ], ct);

        var id = await db.Assignments
            .Where(a => a.Source == AssignmentSource.Manual && a.SourceRef == key)
            .Select(a => a.Id)
            .SingleAsync(ct);
        return Results.Json(new AddAssignmentResponse(id, title), statusCode: StatusCodes.Status201Created);
    }

    public static string Key(Uri url)
    {
        var host = url.IdnHost.TrimEnd('.').ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }

        var path = url.AbsolutePath.TrimEnd('/');
        var query = url.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.StartsWith("utm_", StringComparison.OrdinalIgnoreCase))
            .ToList();
        return host + path + (query.Count > 0 ? "?" + string.Join('&', query) : "");
    }

    private async Task<DuplicateAssignment?> FindByKeyAsync(string key, CancellationToken ct)
    {
        var withLinks = await db.Assignments
            .Where(a => a.Url != null)
            .Select(a => new DuplicateAssignment(a.Title, a.Source, a.Url!))
            .ToListAsync(ct);
        return withLinks.FirstOrDefault(a =>
            Uri.TryCreate(a.Url, UriKind.Absolute, out var existing) && Key(existing) == key);
    }

    private static string? Shorten(string? title) =>
        title is { Length: > MaxTitleLength } ? title[..MaxTitleLength].TrimEnd() : title;

    private static IResult Error(int status, string code, string message, string? title = null, AssignmentSource? source = null) =>
        Results.Json(new AddAssignmentErrorDto(code, message, title, source), statusCode: status);

    private sealed record DuplicateAssignment(string Title, AssignmentSource Source, string Url);
}

public sealed record AddAssignmentRequest(string? Url, string? Title, string? Text);

public sealed record AddAssignmentResponse(Guid Id, string Title);

public sealed record AddAssignmentErrorDto(string Code, string Message, string? Title, AssignmentSource? Source);
