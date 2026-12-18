using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Matching;

namespace Trynet.Api.Api;

public sealed class MarketRadarHandler(
    TrynetDbContext db, AssignmentSnapshotCache snapshots, DatabaseRoleList roleLists, TimeProvider timeProvider)
{
    public const int PeriodDays = 30;
    public const int TopCompetencesPerRole = 5;

    private static readonly StringComparer SwedishOrder =
        StringComparer.Create(CultureInfo.GetCultureInfo("sv-SE"), ignoreCase: false);

    public async Task<MarketRadarDto> HandleAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();

        var roleList = roleLists.Current;
        var currentStart = now.AddDays(-PeriodDays);
        var previousStart = now.AddDays(-2 * PeriodDays);

        var snapshot = await snapshots.GetAsync(db, ct);
        var rolesById = snapshot.RolesFor(roleList);
        var assignments = snapshot.Items
            .Where(a => a.RadarDate > previousStart && a.RadarDate <= now)
            .Select(a => new Classified(
                a.Dto.Title,
                a.RadarDate > currentStart,

                a.Dto.MatchedTerms,
                rolesById[a.Dto.Id]))
            .Where(a => AssignmentRelevance.IsRelevant(a.Roles, a.Terms))
            .ToList();

        var current = assignments.Where(a => a.IsCurrent).ToList();
        var previous = assignments.Where(a => !a.IsCurrent).ToList();

        var termRows = Compare(current.SelectMany(a => a.Terms), previous.SelectMany(a => a.Terms))
            .Select(c => new MarketRadarRowDto(c.Key, c.Current, c.Previous, c.Current - c.Previous))
            .ToList();

        var roleRows = Compare(current.SelectMany(a => a.Roles), previous.SelectMany(a => a.Roles))
            .Select(c => new MarketRadarRoleRowDto(
                c.Key, roleList.AreaOf(c.Key), c.Current, c.Previous, c.Current - c.Previous,
                TopCompetences(assignments.Where(a => a.Roles.Contains(c.Key)))))
            .ToList();

        var titlesWithoutRole = assignments
            .Where(a => a.Roles.Count == 0)
            .GroupBy(a => a.Title.Trim(), StringComparer.Ordinal)
            .Select(g => new MarketRadarTitleCountDto(g.Key, g.Count()))
            .OrderByDescending(t => t.Count)
            .ThenBy(t => t.Title, SwedishOrder)
            .ToList();

        return new MarketRadarDto(
            Period(currentStart, now, current),
            Period(previousStart, currentStart, previous),
            termRows,
            roleRows,
            titlesWithoutRole);
    }

    private static MarketRadarPeriodDto Period(DateTimeOffset from, DateTimeOffset to, List<Classified> assignments) =>
        new(from, to, assignments.Count);

    private static IEnumerable<(string Key, int Current, int Previous)> Compare(
        IEnumerable<string> currentKeys, IEnumerable<string> previousKeys)
    {
        var current = currentKeys.CountBy(k => k).ToDictionary(StringComparer.Ordinal);
        var previous = previousKeys.CountBy(k => k).ToDictionary(StringComparer.Ordinal);
        return current.Keys.Union(previous.Keys)
            .Select(k => (k, current.GetValueOrDefault(k), previous.GetValueOrDefault(k)))
            .OrderByDescending(c => c.Item2)
            .ThenBy(c => c.k, SwedishOrder);
    }

    private static IReadOnlyList<MarketRadarTermCountDto> TopCompetences(IEnumerable<Classified> assignmentsWithRole) =>
        assignmentsWithRole
            .SelectMany(a => a.Terms)
            .CountBy(t => t)
            .OrderByDescending(t => t.Value)
            .ThenBy(t => t.Key, SwedishOrder)
            .Take(TopCompetencesPerRole)
            .Select(t => new MarketRadarTermCountDto(t.Key, t.Value))
            .ToList();

    private sealed record Classified(
        string Title, bool IsCurrent, IReadOnlyList<string> Terms, IReadOnlyList<string> Roles);
}

public sealed record MarketRadarDto(
    MarketRadarPeriodDto Current,
    MarketRadarPeriodDto Previous,
    IReadOnlyList<MarketRadarRowDto> Rows,
    IReadOnlyList<MarketRadarRoleRowDto> Roles,
    IReadOnlyList<MarketRadarTitleCountDto> TitlesWithoutRole);

public sealed record MarketRadarPeriodDto(DateTimeOffset From, DateTimeOffset To, int AssignmentCount);

public sealed record MarketRadarRowDto(string Term, int Current, int Previous, int Change);

public sealed record MarketRadarRoleRowDto(
    string Role, string Area, int Current, int Previous, int Change, IReadOnlyList<MarketRadarTermCountDto> TopCompetences);

public sealed record MarketRadarTermCountDto(string Term, int Count);

public sealed record MarketRadarTitleCountDto(string Title, int Count);
