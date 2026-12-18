using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Matching;
using Trynet.Api.Sources;

namespace Trynet.Api.Api;

public sealed record LocationAdminSynonymDto(Guid Id, string Name);

public sealed record LocationAdminDto(
    Guid Id, string Name, string Kind, Guid? CountyId, string Group, IReadOnlyList<LocationAdminSynonymDto> Synonyms,
    string? UpdatedBy, DateTimeOffset UpdatedAt, bool UpdatedBySystem);

public sealed record LocationAdminCountyDto(Guid Id, string Name);

public sealed record LocationAdminListDto(IReadOnlyList<LocationAdminCountyDto> Counties, IReadOnlyList<LocationAdminDto> Locations);

public sealed record CreateLocationRequest(string? Name, Guid? CountyId);

public sealed record UpdateLocationRequest(string? Name, Guid? CountyId, bool KeepOldNameAsSynonym);

public sealed record AddLocationSynonymRequest(string? Name);

public sealed record UnrecognizedLocationDto(string Text, int Count);

public sealed record UnrecognizedLocationsDto(int AssignmentCount, IReadOnlyList<UnrecognizedLocationDto> Texts);

public sealed class LocationAdminHandler(
    TrynetDbContext db,
    DatabaseLocationList locationList,
    AssignmentSnapshotCache snapshots,
    AssignmentVisibility visibility,
    ICurrentUser currentUser)
{
    public const string RemoteGroup = "Distans och hybrid";
    public const string NoCountyGroup = "Utan län";

    public const int UnrecognizedListLength = 300;

    private static readonly Comparer<string> SwedishOrder =
        Comparer<string>.Create(CultureInfo.GetCultureInfo("sv-SE").CompareInfo.Compare);

    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;

        var rows = await db.Locations.Include(l => l.Synonyms).AsNoTracking().ToListAsync(ct);
        var names = await UserDisplayNames.LoadAsync(db, rows.Select(r => r.UpdatedBy), currentUser, ct);
        var counties = rows.Where(r => r.Kind == LocationKinds.County).OrderBy(r => r.Code ?? r.Name, StringComparer.Ordinal).ToList();
        var countyNames = counties.ToDictionary(c => c.Id, c => c.Name);

        var ordered = rows
            .OrderBy(r => GroupOrder(r, counties))
            .ThenBy(r => r.Kind == LocationKinds.County ? 0 : 1)
            .ThenBy(r => r.Name, SwedishOrder)
            .Select(r => ToDto(r, countyNames, names))
            .ToList();
        return Results.Ok(new LocationAdminListDto(counties.Select(c => new LocationAdminCountyDto(c.Id, c.Name)).ToList(), ordered));
    }

    public async Task<IResult> CreateAsync(CreateLocationRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        if (ValidateName(request.Name, out var name, out var normalizedName) is { } nameError) return nameError;
        if (await ValidateCountyAsync(request.CountyId, ct) is { } countyError) return countyError;
        if (await CheckNameConflictAsync(normalizedName, excludeLocationId: null, ct) is { } conflict) return conflict;

        var location = new LocationEntity
        {
            Id = Guid.NewGuid(), Name = name, NormalizedName = normalizedName, Kind = LocationKinds.Place,
            CountyId = request.CountyId, UpdatedBy = currentUser.UserId, UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.Locations.Add(location);
        if (await TrySaveChangesAsync(ct) is { } writeConflict) return writeConflict;
        await ReloadAsync();
        return Results.Ok(await ReadDtoAsync(location.Id, ct));
    }

    public async Task<IResult> UpdateAsync(Guid id, UpdateLocationRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var location = await db.Locations.Include(l => l.Synonyms).FirstOrDefaultAsync(l => l.Id == id, ct);
        if (location is null) return Results.NotFound();
        if (ValidateName(request.Name, out var newName, out var normalizedNewName) is { } nameError) return nameError;

        var countyId = location.Kind == LocationKinds.Place ? request.CountyId : null;
        if (await ValidateCountyAsync(countyId, ct) is { } countyError) return countyError;

        var oldName = location.Name;
        var normalizedChanged = !string.Equals(normalizedNewName, location.NormalizedName, StringComparison.Ordinal);
        if (normalizedChanged)
        {
            if (await CheckNameConflictAsync(normalizedNewName, excludeLocationId: location.Id, ct) is { } conflict) return conflict;
            if (location.Synonyms.Any(s => s.NormalizedName == normalizedNewName))
            {
                return Results.BadRequest("Det nya namnet är redan en synonym till den här orten. Ta bort synonymen först om du vill byta namn till den.");
            }
        }

        location.Name = newName;
        location.NormalizedName = normalizedNewName;
        location.CountyId = countyId;
        location.UpdatedBy = currentUser.UserId;
        location.UpdatedAt = DateTimeOffset.UtcNow;
        if (normalizedChanged && request.KeepOldNameAsSynonym)
        {
            db.LocationSynonyms.Add(new LocationSynonymEntity
            {
                Id = Guid.NewGuid(), LocationId = location.Id, Name = oldName, NormalizedName = RoleNameRules.Normalize(oldName),
            });
        }

        if (await TrySaveChangesAsync(ct) is { } writeConflict) return writeConflict;
        await ReloadAsync();
        return Results.Ok(await ReadDtoAsync(location.Id, ct));
    }

    public async Task<IResult> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var location = await db.Locations.Include(l => l.Synonyms).FirstOrDefaultAsync(l => l.Id == id, ct);
        if (location is null) return Results.NotFound();
        if (location.Kind != LocationKinds.Place)
        {
            return Results.Conflict("Län, Distans och Hybrid kan inte tas bort. Byt namn eller ändra synonymerna i stället.");
        }

        db.LocationSynonyms.RemoveRange(location.Synonyms);
        db.Locations.Remove(location);
        if (await TrySaveChangesAsync(ct) is { } writeConflict) return writeConflict;
        await ReloadAsync();
        return Results.NoContent();
    }

    public async Task<IResult> AddSynonymAsync(Guid id, AddLocationSynonymRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var location = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (location is null) return Results.NotFound();
        if (ValidateName(request.Name, out var name, out var normalizedName) is { } nameError) return nameError;
        if (string.Equals(normalizedName, location.NormalizedName, StringComparison.Ordinal))
        {
            return Results.BadRequest("En synonym kan inte vara samma som ortens eget namn.");
        }

        if (await CheckNameConflictAsync(normalizedName, excludeLocationId: null, ct) is { } conflict) return conflict;

        db.LocationSynonyms.Add(new LocationSynonymEntity { Id = Guid.NewGuid(), LocationId = location.Id, Name = name, NormalizedName = normalizedName });
        location.UpdatedBy = currentUser.UserId;
        location.UpdatedAt = DateTimeOffset.UtcNow;
        if (await TrySaveChangesAsync(ct) is { } writeConflict) return writeConflict;
        await ReloadAsync();
        return Results.Ok(await ReadDtoAsync(location.Id, ct));
    }

    public async Task<IResult> RemoveSynonymAsync(Guid id, Guid synonymId, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var location = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (location is null) return Results.NotFound();
        var synonym = await db.LocationSynonyms.FirstOrDefaultAsync(s => s.Id == synonymId && s.LocationId == id, ct);
        if (synonym is null) return Results.NotFound();

        db.LocationSynonyms.Remove(synonym);
        location.UpdatedBy = currentUser.UserId;
        location.UpdatedAt = DateTimeOffset.UtcNow;
        if (await TrySaveChangesAsync(ct) is { } writeConflict) return writeConflict;
        await ReloadAsync();
        return Results.NoContent();
    }

    public async Task<IResult> ExportAsync(CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var rows = await db.Locations.Include(l => l.Synonyms).AsNoTracking().ToListAsync(ct);
        var counties = rows.Where(r => r.Kind == LocationKinds.County).OrderBy(r => r.Code ?? r.Name, StringComparer.Ordinal).ToList();
        var countyNames = counties.ToDictionary(c => c.Id, c => c.Name);
        var entries = rows
            .OrderBy(r => GroupOrder(r, counties))
            .ThenBy(r => r.Kind == LocationKinds.County ? 0 : 1)
            .ThenBy(r => r.Name, SwedishOrder)
            .Select(r => new
            {
                ort = r.Name,
                sort = r.Kind,
                kod = r.Code,
                län = r.CountyId is { } c ? countyNames.GetValueOrDefault(c) : null,
                synonymer = r.Synonyms.Select(s => s.Name).OrderBy(n => n, SwedishOrder).ToList(),
            })
            .ToList();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(entries, new JsonSerializerOptions { WriteIndented = true });
        return Results.File(bytes, contentType: "application/json", fileDownloadName: "ortlista.json");
    }

    public async Task<IResult> UnrecognizedAsync(CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        var isHidden = await visibility.LoadAsync(ct);
        var snapshot = await snapshots.GetAsync(db, ct);
        var matches = snapshot.LocationsFor(locationList.Current);
        var texts = snapshot.Items
            .Select(i => i.Dto)
            .Where(a => !isHidden(a.Id, a.Source, a.LastSeenAt))
            .Where(a => !string.IsNullOrWhiteSpace(a.Location) && matches[a.Id].Count == 0)
            .GroupBy(a => string.Join(' ', a.Location!.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), StringComparer.OrdinalIgnoreCase)
            .Select(g => new UnrecognizedLocationDto(g.First().Location!.Trim(), g.Count()))
            .OrderByDescending(t => t.Count)
            .ThenBy(t => t.Text, SwedishOrder)
            .ToList();
        return Results.Ok(new UnrecognizedLocationsDto(texts.Sum(t => t.Count), texts.Take(UnrecognizedListLength).ToList()));
    }

    private static int GroupOrder(LocationEntity r, List<LocationEntity> counties)
    {
        if (r.Kind is LocationKinds.Remote or LocationKinds.Hybrid) return 0;
        var countyId = r.Kind == LocationKinds.County ? r.Id : r.CountyId;
        if (countyId is null) return int.MaxValue;
        return 1 + counties.FindIndex(c => c.Id == countyId);
    }

    private static string GroupOf(LocationEntity r, IReadOnlyDictionary<Guid, string> countyNames)
    {
        if (r.Kind is LocationKinds.Remote or LocationKinds.Hybrid) return RemoteGroup;
        if (r.Kind == LocationKinds.County) return r.Name;
        return r.CountyId is { } c && countyNames.TryGetValue(c, out var county) ? county : NoCountyGroup;
    }

    private async Task<IResult?> ValidateCountyAsync(Guid? countyId, CancellationToken ct)
    {
        if (countyId is null) return null;
        return await db.Locations.AnyAsync(l => l.Id == countyId && l.Kind == LocationKinds.County, ct)
            ? null
            : Results.BadRequest("Välj ett av länen, eller inget län.");
    }

    private static IResult? ValidateName(string? rawName, out string name, out string normalizedName)
    {
        var error = RoleNameRules.Validate(rawName, out name, out normalizedName);
        if (error is null && name.Length > LocationEntity.NameMaxLength) error = $"Namnet får vara högst {LocationEntity.NameMaxLength} tecken.";
        return error is null ? null : Results.BadRequest(error);
    }

    private async Task<IResult?> CheckNameConflictAsync(string normalizedName, Guid? excludeLocationId, CancellationToken ct)
    {
        var location = await db.Locations.AsNoTracking()
            .Where(l => l.NormalizedName == normalizedName && (excludeLocationId == null || l.Id != excludeLocationId))
            .Select(l => new { l.Id, l.Name }).FirstOrDefaultAsync(ct);
        if (location is not null)
        {
            return Results.BadRequest(new AdminNameConflictDto(
                $"Orten \"{location.Name}\" finns redan (versaler, accenter och bindestreck räknas inte).", location.Id));
        }

        var synonym = await db.LocationSynonyms.AsNoTracking()
            .Where(s => s.NormalizedName == normalizedName && (excludeLocationId == null || s.LocationId != excludeLocationId))
            .Join(db.Locations, s => s.LocationId, l => l.Id, (s, l) => new { s.Name, LocationName = l.Name, LocationId = l.Id })
            .FirstOrDefaultAsync(ct);
        return synonym is null
            ? null
            : Results.BadRequest(new AdminNameConflictDto(
                $"\"{synonym.Name}\" finns redan som synonym till orten \"{synonym.LocationName}\".", synonym.LocationId));
    }

    private async Task<IResult?> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException)
        {
            return Results.Conflict("Ändringen kunde inte sparas. Orten kan ha ändrats samtidigt — ladda om listan och försök igen.");
        }
    }

    private Task ReloadAsync() => locationList.ReloadAsync(CancellationToken.None);

    private async Task<LocationAdminDto> ReadDtoAsync(Guid id, CancellationToken ct)
    {
        var location = await db.Locations.Include(l => l.Synonyms).AsNoTracking().FirstAsync(l => l.Id == id, ct);
        var countyNames = await db.Locations.AsNoTracking().Where(l => l.Kind == LocationKinds.County)
            .ToDictionaryAsync(l => l.Id, l => l.Name, ct);
        return ToDto(location, countyNames, await UserDisplayNames.LoadAsync(db, [location.UpdatedBy], currentUser, ct));
    }

    private static LocationAdminDto ToDto(LocationEntity l, IReadOnlyDictionary<Guid, string> countyNames, IReadOnlyDictionary<string, string> names) => new(
        l.Id, l.Name, l.Kind, l.CountyId, GroupOf(l, countyNames),
        l.Synonyms.OrderBy(s => s.Name, SwedishOrder).Select(s => new LocationAdminSynonymDto(s.Id, s.Name)).ToList(),
        UserDisplayNames.Display(l.UpdatedBy, names), l.UpdatedAt, UserDisplayNames.IsSystem(l.UpdatedBy));
}
