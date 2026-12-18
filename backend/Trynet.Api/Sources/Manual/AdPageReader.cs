using System.Globalization;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Trynet.Api.Events;

namespace Trynet.Api.Sources.Manual;

public sealed class AdPageReader(HttpClient httpClient, ILogger<AdPageReader> logger, TrynetEventRecorder? events = null)
{
    public const int MaxRedirects = 3;
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int MinTextLength = 300;
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static readonly HtmlParser HtmlParser = new();
    private static readonly string[] HtmlTypes = ["text/html", "application/xhtml+xml"];

    static AdPageReader() => System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

    public async Task<AdPage> ReadAsync(Uri url, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            var html = await GetHtmlAsync(url, timeout.Token);
            return html is null ? AdPage.Unreadable(null) : Extract(html);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.ManualAdPageUnreadable)
                { Host = url.Host, Reason = TrynetEventReasons.Timeout }, null,
                "Tidsgräns vid läsning av en annonssida hos {Host}", url.Host);
        }
        catch (HttpRequestException ex)
        {

            var blocked = ex.InnerException is BlockedAddressException;
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.ManualAdPageUnreadable)
                { Host = url.Host, HttpStatus = HttpFailure.StatusOf(ex), Reason = blocked ? TrynetEventReasons.Blocked : TrynetEventReasons.Network }, null,
                "Kunde inte läsa en annonssida hos {Host} ({Error})", url.Host,
                blocked ? "spärrad adress" : ex.HttpRequestError.ToString());
        }

        return AdPage.Unreadable(null);
    }

    private async Task<string?> GetHtmlAsync(Uri url, CancellationToken ct)
    {
        for (var redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml");
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
            {
                var next = location.IsAbsoluteUri ? location : new Uri(url, location);
                if (redirects == MaxRedirects || !PublicUrlGuard.IsAllowed(next) || ForbiddenSources.IsForbidden(next))
                {
                    await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.ManualAdPageUnreadable)
                        { Host = url.Host, Reason = TrynetEventReasons.TooManyRedirects }, null,
                        "En annonssida hos {Host} omdirigerades för många gånger eller till en spärrad adress", url.Host);
                    return null;
                }

                url = next;
                continue;
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (response.StatusCode != HttpStatusCode.OK
                || mediaType is null || !HtmlTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase)
                || response.Content.Headers.ContentLength > MaxBytes)
            {
                var notOk = response.StatusCode != HttpStatusCode.OK;
                await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.ManualAdPageUnreadable)
                {
                    Host = url.Host,
                    HttpStatus = notOk ? (int)response.StatusCode : null,
                    Reason = notOk ? null : response.Content.Headers.ContentLength > MaxBytes ? TrynetEventReasons.TooLarge : TrynetEventReasons.NotHtml,
                }, null, "En annonssida hos {Host} gav {Status} ({MediaType})", url.Host, (int)response.StatusCode, mediaType);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > MaxBytes)
                {
                    await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.ManualAdPageUnreadable)
                        { Host = url.Host, Reason = TrynetEventReasons.TooLarge }, null,
                        "En annonssida hos {Host} är större än {MaxBytes} byte", url.Host, MaxBytes);
                    return null;
                }

                buffer.Write(chunk, 0, read);
            }

            var charset = response.Content.Headers.ContentType?.CharSet?.Trim('"');
            var encoding = System.Text.Encoding.UTF8;
            try
            {
                if (!string.IsNullOrWhiteSpace(charset))
                {
                    encoding = System.Text.Encoding.GetEncoding(charset);
                }
            }
            catch (ArgumentException)
            {

            }

            return encoding.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
    }

    internal static AdPage Extract(string html)
    {
        var document = HtmlParser.ParseDocument(html);
        var ldObjects = LinkedData(document).ToList();
        JsonElement? posting = ldObjects.Where(o => HasType(o, "JobPosting")).Select(o => (JsonElement?)o).FirstOrDefault();

        var title = Clean(posting is null ? null : Text(posting.Value, "title"))
            ?? Clean(document.QuerySelector("meta[property='og:title']")?.GetAttribute("content"))
            ?? Clean(document.QuerySelector("h1")?.TextContent)
            ?? Clean(document.Title);

        var postingText = posting is null ? null : HtmlText.ExtractPlainText(Text(posting.Value, "description") ?? "");
        var text = IsWhole(postingText) ? postingText : PageText(document);
        if (title is null || !IsWhole(text))
        {
            return AdPage.Unreadable(title);
        }

        return new AdPage(true, title, text, PublishedAt(ldObjects), Location(posting));
    }

    private static bool IsWhole(string? text) =>
        text is not null
        && text.Length >= MinTextLength
        && !text.TrimEnd().EndsWith("...", StringComparison.Ordinal)
        && !text.TrimEnd().EndsWith('…');

    private static string? PageText(IDocument document)
    {
        var container = document.QuerySelector("article") ?? document.QuerySelector("main");
        if (container is null)
        {
            return null;
        }

        foreach (var element in container.QuerySelectorAll("script, style, noscript, nav, form, h1").ToList())
        {
            element.Remove();
        }

        const string blocks = "p, li, h2, h3, h4";
        var text = string.Join("\n\n", container.QuerySelectorAll(blocks)
            .Where(element => element.QuerySelector(blocks) is null)
            .Select(element => element.TextContent.Trim())
            .Where(line => line.Length > 0));
        return text.Length == 0 ? null : text;
    }

    private static IEnumerable<JsonElement> LinkedData(IDocument document)
    {
        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json']"))
        {
            JsonElement root;
            try
            {
                using var json = JsonDocument.Parse(script.TextContent);
                root = json.RootElement.Clone();
            }
            catch (JsonException)
            {
                continue;
            }

            foreach (var item in Flatten(root))
            {
                yield return item;
            }
        }
    }

    private static IEnumerable<JsonElement> Flatten(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray().SelectMany(Flatten);
        }

        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("@graph", out var graph))
        {
            return Flatten(graph).Prepend(element);
        }

        return element.ValueKind == JsonValueKind.Object ? [element] : [];
    }

    private static bool HasType(JsonElement element, string name) =>
        element.TryGetProperty("@type", out var type)
        && (type.ValueKind == JsonValueKind.String && type.GetString() == name
            || type.ValueKind == JsonValueKind.Array && type.EnumerateArray().Any(t => t.ValueKind == JsonValueKind.String && t.GetString() == name));

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? PublishedAt(List<JsonElement> ldObjects)
    {
        var date = ldObjects.Where(o => HasType(o, "JobPosting")).Select(o => Text(o, "datePosted") ?? Text(o, "datePublished"))
            .Concat(ldObjects.Where(o => HasType(o, "Job")).Select(o => Text(o, "datePublished")))
            .FirstOrDefault(d => d is not null);
        return date is not null
            && DateTimeOffset.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                ? parsed.ToUniversalTime()
                : null;
    }

    private static string? Location(JsonElement? posting)
    {
        if (posting is not { } p || !p.TryGetProperty("jobLocation", out var location))
        {
            return null;
        }

        var first = location.ValueKind == JsonValueKind.Array ? location.EnumerateArray().FirstOrDefault() : location;
        return first.ValueKind == JsonValueKind.Object
            && first.TryGetProperty("address", out var address)
            && address.ValueKind == JsonValueKind.Object
                ? Clean(Text(address, "addressLocality"))
                : null;
    }

    private static string? Clean(string? value)
    {
        var text = WebUtility.HtmlDecode(value ?? "").Trim();
        return text.Length == 0 ? null : text;
    }
}

public sealed record AdPage(bool Readable, string? Title, string? Text, DateTimeOffset? PublishedAt, string? Location)
{
    public static AdPage Unreadable(string? title) => new(false, title, null, null, null);
}
