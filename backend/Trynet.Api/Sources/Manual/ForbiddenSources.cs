namespace Trynet.Api.Sources.Manual;

public static class ForbiddenSources
{
    private static readonly string[] Domains = ["demosourcel.invalid", "demosourcek.invalid", "market.demosourcem.invalid"];

    public static bool IsForbidden(Uri uri)
    {
        var host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        if (Domains.Any(domain => host == domain || host.EndsWith("." + domain, StringComparison.Ordinal)))
        {
            return true;
        }

        if (host.Split('.').Contains("demosourceblocked"))
        {
            return true;
        }

        return (host == "demosourcem.invalid" || host.EndsWith(".demosourcem.invalid", StringComparison.Ordinal))
            && (uri.AbsolutePath.Equals("/market", StringComparison.OrdinalIgnoreCase)
                || uri.AbsolutePath.StartsWith("/market/", StringComparison.OrdinalIgnoreCase));
    }
}
