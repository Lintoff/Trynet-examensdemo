using Trynet.Api.Data;

namespace Trynet.Api.Api;

public static class AssignmentQueries
{

    public static IQueryable<AssignmentDto> ToDto(this IQueryable<Assignment> query) =>
        query.Select(a => new AssignmentDto(
            a.Id, a.Source, a.Title, a.Location, a.Company, a.Url, a.Description, a.PublishedAt, a.LastSeenAt,
            Array.Empty<string>(), a.MailBroker));
}
