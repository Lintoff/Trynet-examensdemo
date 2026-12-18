using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;

namespace Trynet.Api.Api;

public sealed record LocationFilterItemDto(Guid Id, string Name, string Kind, Guid? CountyId);

public sealed record AssignmentLocationsDto(
    IReadOnlyList<LocationFilterItemDto> Locations, IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> ByAssignment);

public sealed class AssignmentLocationsHandler(
    TrynetDbContext db, AssignmentSnapshotCache snapshots, DatabaseLocationList locationList, ICurrentUser currentUser)
{
    public async Task<IResult> HandleAsync(CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var list = locationList.Current;
        var snapshot = await snapshots.GetAsync(db, ct);
        var byAssignment = snapshot.LocationsFor(list)
            .Where(kv => kv.Value.Count > 0)
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        var locations = list.Entries.Select(e => new LocationFilterItemDto(e.Id, e.Name, e.Kind, e.CountyId)).ToList();
        return Results.Ok(new AssignmentLocationsDto(locations, byAssignment));
    }
}
