using Trynet.Api.Matching;
using Trynet.Api.Sources;
using Trynet.Api.Data;

namespace Trynet.Api.Api;

public sealed class AssignmentListHandler(
    TrynetDbContext db, AssignmentSnapshotCache snapshots, AssignmentVisibility visibility)
{
    public async Task<IReadOnlyList<AssignmentDto>> ListVisibleAsync(CancellationToken ct) =>
        (await LoadAsync(ct)).Visible;

    public async Task<IResult> HandleAsync(HttpContext http, CancellationToken ct)
    {
        var (visible, etag) = await LoadAsync(ct);
        http.Response.Headers.CacheControl = "private, no-cache";
        http.Response.Headers.ETag = etag;
        return http.Request.Headers.IfNoneMatch.Contains(etag)
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : Results.Ok(visible);
    }

    private async Task<(IReadOnlyList<AssignmentDto> Visible, string ETag)> LoadAsync(CancellationToken ct)
    {
        var isHidden = await visibility.LoadAsync(ct);
        var snapshot = await snapshots.GetAsync(db, ct);
        var visible = snapshot.Items
            .Select(i => i.Dto)
            .Where(a => !isHidden(a.Id, a.Source, a.LastSeenAt))
            .ToList();
        return (visible, snapshot.ETagFor(visible.Select(a => a.Id)));
    }
}
