using System.Security.Cryptography;
using System.Text;

namespace Trynet.Api.Data;

public enum SourceRefKind
{
    NativeId,
    Url,
    Hash,
}

public class Assignment
{
    public Guid Id { get; set; }

    public AssignmentSource Source { get; set; }

    public required string SourceRef { get; set; }

    public SourceRefKind SourceRefKind { get; set; }

    public string? Url { get; set; }

    public required string Title { get; set; }

    public string? Company { get; set; }

    public string? MailBroker { get; set; }

    public string? CompanyNormalized { get; set; }

    public string? Description { get; set; }

    public string? Location { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    public DateTimeOffset FirstSeenAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public string? PriceStatus { get; set; }

    public decimal? PriceMin { get; set; }

    public decimal? PriceMax { get; set; }

    public string? PriceCurrency { get; set; }

    public string? PriceUnit { get; set; }

    public string? PriceKind { get; set; }

    public string? PriceQuote { get; set; }

    public string? PricePromptVersion { get; set; }

    public DateTimeOffset? PriceReadAt { get; set; }

    public string? PriceTextHash { get; set; }

    public static (string Value, SourceRefKind Kind) ComputeSourceRef(
        AssignmentSource source, string? nativeId, string? url, string title, string? location)
    {
        if (!string.IsNullOrWhiteSpace(nativeId))
        {
            return (nativeId.Trim(), SourceRefKind.NativeId);
        }

        if (!string.IsNullOrWhiteSpace(url))
        {
            return (NormalizeUrl(url), SourceRefKind.Url);
        }

        var normalizedTitle = Normalize(title);
        var normalizedLocation = Normalize(location);
        var hashInput = $"{source}|{normalizedTitle}|{normalizedLocation}";
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(hashInput));
        return (Convert.ToHexStringLower(hashBytes), SourceRefKind.Hash);
    }

    private static string NormalizeUrl(string url)
    {
        var trimmed = url.Trim().ToLowerInvariant();
        var withoutQuery = trimmed.Split('?', 2)[0];
        return withoutQuery.TrimEnd('/');
    }

    private static string Normalize(string? value) => value?.Trim().ToLowerInvariant() ?? string.Empty;
}

public static class AssignmentPriceStatus
{

    public const string Amount = "amount";

    public const string NoAmount = "no_amount";

    public const string None = "none";

    public const string Unclear = "unclear";
}
