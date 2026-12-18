namespace Trynet.Api.Events;

public sealed record TrynetEvent(string Code)
{
    public string? Source { get; init; }
    public int? HttpStatus { get; init; }

    public string? Reason { get; init; }
    public Guid? AssignmentId { get; init; }
    public Guid? MailMessageId { get; init; }
    public string? ConsultantId { get; init; }
    public string? AdUrl { get; init; }
    public string? Host { get; init; }
    public string? Route { get; init; }
    public string? Function { get; init; }

    public int? Number { get; init; }

    public TrynetEvent From(Exception ex) => this with
    {
        HttpStatus = HttpFailure.StatusOf(ex),
        Reason = ex is TaskCanceledException or TimeoutException ? TrynetEventReasons.Timeout : ex.GetType().Name,
    };
}

public static class TrynetEventReasons
{
    public const string Timeout = "Tidsgräns";
    public const string Network = "Network";
    public const string Blocked = "blocked";
    public const string TooManyRedirects = "redirects";
    public const string NotHtml = "not-html";
    public const string TooLarge = "too-large";
    public const string AiError = "ai-error";
    public const string Unreadable = "unreadable";
    public const string InvalidAssignment = "invalid-assignment";
    public const string NoAssignment = "no-assignment";
    public const string ZeroResults = "NollTraffar";
}

public static class TrynetEventFunctions
{
    public const string Match = "Matcha";
    public const string Individual = "enskild";
    public const string Cv = "CV";
    public const string ProfileAdditions = "Profilförslag";
    public const string Price = "Pris";
    public const string Mail = "Mejl";
}
