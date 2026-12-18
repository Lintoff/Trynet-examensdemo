using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Api;
using Trynet.Api.Data;

namespace Trynet.Api.Matching;

public sealed class AssignmentSnapshotCache(AssignmentTermMatcher termMatcher)
{

    private readonly string _instance = Guid.NewGuid().ToString("N")[..8];
    private readonly SemaphoreSlim _buildLock = new(1, 1);
    private long _dataVersion;
    private long _buildNumber;
    private volatile Snapshot? _snapshot;

    public void MarkChanged() => Interlocked.Increment(ref _dataVersion);

    public async Task<Snapshot> GetAsync(TrynetDbContext db, CancellationToken ct)
    {
        var current = _snapshot;
        if (IsCurrent(current))
        {
            return current!;
        }

        await _buildLock.WaitAsync(ct);
        try
        {
            current = _snapshot;
            if (IsCurrent(current))
            {
                return current!;
            }

            var dataVersion = Interlocked.Read(ref _dataVersion);
            var vocabularyVersion = termMatcher.VocabularyVersionId;
            var assignments = await db.Assignments.AsNoTracking()
                .OrderByDescending(a => a.PublishedAt)
                .ToListAsync(ct);
            var items = assignments.Select(a => new SnapshotItem(
                    new AssignmentDto(a.Id, a.Source, a.Title, a.Location, a.Company, a.Url, a.Description,
                        a.PublishedAt, a.LastSeenAt, termMatcher.Match(a.Title, a.Description, a.Company), a.MailBroker,
                        AssignmentPriceDto.From(a)),
                    a.PublishedAt ?? a.FirstSeenAt,
                    CandidateMatcher.CanAssess(a),
                    a.FirstSeenAt))
                .ToList();

            var built = new Snapshot(
                $"{_instance}-{Interlocked.Increment(ref _buildNumber)}", dataVersion, vocabularyVersion, items);
            _snapshot = built;
            return built;
        }
        finally
        {
            _buildLock.Release();
        }
    }

    private bool IsCurrent(Snapshot? snapshot) =>
        snapshot is not null
        && snapshot.DataVersion == Interlocked.Read(ref _dataVersion)
        && snapshot.VocabularyVersion == termMatcher.VocabularyVersionId;

    public sealed record SnapshotItem(AssignmentDto Dto, DateTimeOffset RadarDate, bool CanAssess, DateTimeOffset FirstSeenAt);

    public sealed class Snapshot(string stamp, long dataVersion, string? vocabularyVersion, IReadOnlyList<SnapshotItem> items)
    {
        private volatile RoleCache? _roles;
        private volatile LocationCache? _locations;

        public string Stamp { get; } = stamp;

        internal long DataVersion { get; } = dataVersion;

        internal string? VocabularyVersion { get; } = vocabularyVersion;

        public IReadOnlyList<SnapshotItem> Items { get; } = items;

        public IReadOnlyDictionary<Guid, SnapshotItem> ById { get; } = items.ToDictionary(i => i.Dto.Id);

        public IReadOnlyDictionary<Guid, IReadOnlyList<string>> RolesFor(RoleList roleList)
        {
            var cached = _roles;
            if (cached is not null && ReferenceEquals(cached.RoleList, roleList))
            {
                return cached.Roles;
            }

            var roles = Items.ToDictionary(i => i.Dto.Id, i => roleList.Match(i.Dto.Title));
            _roles = new RoleCache(roleList, roles);
            return roles;
        }

        public IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> LocationsFor(LocationList locationList)
        {
            var cached = _locations;
            if (cached is not null && ReferenceEquals(cached.LocationList, locationList))
            {
                return cached.Locations;
            }

            var locations = Items.ToDictionary(i => i.Dto.Id, i => locationList.Match(i.Dto.Location));
            _locations = new LocationCache(locationList, locations);
            return locations;
        }

        public string ETagFor(IEnumerable<Guid> visibleIds)
        {
            var ids = string.Join(',', visibleIds);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ids)))[..16];
            return $"W/\"{Stamp}-{hash}\"";
        }

        private sealed record RoleCache(RoleList RoleList, IReadOnlyDictionary<Guid, IReadOnlyList<string>> Roles);

        private sealed record LocationCache(LocationList LocationList, IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> Locations);
    }
}
