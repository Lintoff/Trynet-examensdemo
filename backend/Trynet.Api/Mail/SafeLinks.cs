using System.Text.RegularExpressions;

namespace Trynet.Api.Mail;

public static class SafeLinks
{
    private const string HostSuffix = ".safelinks.protection.outlook.com";

    private static readonly Regex Wrapped = new(
        @"https?://[a-z0-9.-]+\.safelinks\.protection\.outlook\.com/\?[^\s<>""]+",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static string UnwrapUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || !uri.Host.EndsWith(HostSuffix, StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length != 2 || parts[0] != "url")
            {
                continue;
            }

            var target = Uri.UnescapeDataString(parts[1].Replace('+', ' '));
            var isWebAddress = Uri.TryCreate(target, UriKind.Absolute, out var inner)
                && (inner.Scheme == Uri.UriSchemeHttps || inner.Scheme == Uri.UriSchemeHttp);
            return isWebAddress ? target : url;
        }

        return url;
    }

    public static string UnwrapAll(string text) => Wrapped.Replace(text, match => UnwrapUrl(match.Value));
}
