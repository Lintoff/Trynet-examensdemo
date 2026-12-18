namespace Trynet.Api.Sources;

public sealed record FetchedAssignment(
    string? NativeId,
    string? Url,
    string Title,
    string? Company,
    string? Description,
    string? Location,
    DateTimeOffset? PublishedAt,
    bool DetailsFetched, string? MailBroker = null);
