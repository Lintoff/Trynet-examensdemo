using System.Text.RegularExpressions;
using Trynet.Api.Data;
using Trynet.Api.Sources;

namespace Trynet.Api.Mail.Parsers;

public sealed partial class DemoSourceKMailParser : IMailAssignmentParser
{
    private const string DemoSourceLHost = "app.demosourcel.invalid";

    public string Name => "demosourcek";

    public AssignmentSource Source => AssignmentSource.DemoSourceK;

    public bool Handles(string senderDomain) => senderDomain == "demosourcek.invalid";

    public IReadOnlyList<FetchedAssignment> Parse(ForwardedMail mail, DateTimeOffset receivedAt)
    {
        var lines = mail.Body.Split('\n').Select(line => line.Trim()).ToList();
        var assignments = new List<FetchedAssignment>();

        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].StartsWith("Matched filters:", StringComparison.Ordinal))
            {
                break;
            }

            var titleLine = TitleWithLink().Match(lines[i]);
            var detailIndex = NextNonEmpty(lines, i + 1);
            if (!titleLine.Success || detailIndex is null)
            {
                continue;
            }

            var details = BrokerAndPlace().Match(lines[detailIndex.Value]);
            if (!details.Success)
            {
                continue;
            }

            var (url, jobId) = DemoSourceLJobLink(titleLine.Groups["url"].Value);
            assignments.Add(new FetchedAssignment(
                NativeId: jobId,
                Url: url,
                Title: titleLine.Groups["title"].Value.Trim(),
                Company: null,
                Description: null,
                Location: Place(details.Groups["place"].Value),
                PublishedAt: receivedAt,
                DetailsFetched: true));
            i = detailIndex.Value;
        }

        return assignments;
    }

    private static int? NextNonEmpty(List<string> lines, int from)
    {
        for (var i = from; i < lines.Count; i++)
        {
            if (lines[i].Length > 0)
            {
                return i;
            }
        }

        return null;
    }

    internal static (string? Url, string? JobId) DemoSourceLJobLink(string link)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri))
        {
            return (null, null);
        }

        if (uri.Host.EndsWith(".safelinks.protection.outlook.com", StringComparison.OrdinalIgnoreCase))
        {
            var wrapped = QueryParameters(uri.Query).FirstOrDefault(p => p.Name == "url").Value;
            if (wrapped is null || !Uri.TryCreate(wrapped, UriKind.Absolute, out uri))
            {
                return (null, null);
            }
        }

        var job = JobPath().Match(uri.AbsolutePath);
        if (uri.Scheme != Uri.UriSchemeHttps
            || !uri.Host.Equals(DemoSourceLHost, StringComparison.OrdinalIgnoreCase)
            || !uri.IsDefaultPort
            || !job.Success)
        {
            return (null, null);
        }

        var kept = QueryParameters(uri.Query)
            .Where(p => !p.Name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase))
            .Select(p => Uri.EscapeDataString(p.Name) + "=" + Uri.EscapeDataString(p.Value))
            .ToList();
        var url = $"https://{DemoSourceLHost}{uri.AbsolutePath}" + (kept.Count > 0 ? "?" + string.Join('&', kept) : "");
        return (url, job.Groups["id"].Value);
    }

    private static IEnumerable<(string Name, string Value)> QueryParameters(string query) =>
        query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .Select(parts => (Unescape(parts[0]), parts.Length > 1 ? Unescape(parts[1]) : ""));

    private static string Unescape(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));

    private static string? Place(string place)
    {
        var name = CountryCode().Replace(place, "").Trim();
        return name.Length == 0 ? null
            : name.Equals("Gothenburg", StringComparison.OrdinalIgnoreCase) ? "Göteborg"
            : name;
    }

    [GeneratedRegex(@"^(?<title>[^\[<][^<]*)<(?<url>https?://[^>\s]+)>$", RegexOptions.CultureInvariant)]
    private static partial Regex TitleWithLink();

    [GeneratedRegex(@"^(?<broker>[^•]+)•\s*(?<place>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex BrokerAndPlace();

    [GeneratedRegex(@"^/uppdrag/(?<id>\d{1,12})/?$", RegexOptions.CultureInvariant)]
    private static partial Regex JobPath();

    [GeneratedRegex(@"\s*\([A-Z]{2,3}\)(\s*\+\s*more)?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex CountryCode();
}
