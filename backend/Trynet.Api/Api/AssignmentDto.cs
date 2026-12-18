using Trynet.Api.Data;

namespace Trynet.Api.Api;

public sealed record AssignmentDto(
    Guid Id,
    AssignmentSource Source,
    string Title,
    string? Location,
    string? Company,
    string? Url,
    string? Description,
    DateTimeOffset? PublishedAt,
    DateTimeOffset LastSeenAt,
    IReadOnlyList<string> MatchedTerms, string? MailBroker = null, AssignmentPriceDto? Price = null);

public sealed record AssignmentPriceDto(
    string Status, decimal? Min, decimal? Max, string? Currency, string? Unit, string? Kind, string? Quote)
{
    public static AssignmentPriceDto? From(Assignment a) => a.PriceStatus is null
        ? null
        : new AssignmentPriceDto(a.PriceStatus, a.PriceMin, a.PriceMax, a.PriceCurrency, a.PriceUnit, a.PriceKind, a.PriceQuote);
}
