using System.Diagnostics;
using OpenTelemetry;

namespace Trynet.Api.Telemetry;

public sealed class SpanScrubber : BaseProcessor<Activity>
{
    public override void OnEnd(Activity activity)
    {
        if (HasUnsafeEventsOrLinks(activity))
        {

            activity.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
            return;
        }

        var urlFull = activity.GetTagItem("url.full") as string;

        List<string>? remove = null;
        foreach (var tag in activity.TagObjects)
        {
            if (!TelemetryAllowlist.SpanAttributes.Contains(tag.Key))
            {
                (remove ??= []).Add(tag.Key);
            }
        }
        if (remove is not null)
        {
            foreach (var key in remove) activity.SetTag(key, null);
        }

        if (urlFull is not null)
        {
            activity.SetTag("url.full", OriginOnly(urlFull));
        }

        activity.DisplayName = SafeDisplayName(activity);

        if (activity.Status == ActivityStatusCode.Error)
        {

            activity.SetStatus(ActivityStatusCode.Error);
        }
    }

    private static bool HasUnsafeEventsOrLinks(Activity activity)
    {
        foreach (var e in activity.Events)
        {
            foreach (var tag in e.Tags)
            {
                if (!TelemetryAllowlist.SpanEventAttributes.Contains(tag.Key)) return true;
            }
        }
        foreach (var link in activity.Links)
        {
            if (link.Tags is null) continue;
            foreach (var tag in link.Tags)
            {
                if (!TelemetryAllowlist.SpanAttributes.Contains(tag.Key)) return true;
            }
        }
        return false;
    }

    internal static string OriginOnly(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.IsDefaultPort ? $"{uri.Scheme}://{uri.Host}" : $"{uri.Scheme}://{uri.Host}:{uri.Port}"
            : "okänd";

    private static string SafeDisplayName(Activity activity)
    {

        if (activity.Source.Name == TrynetTelemetry.Name) return activity.DisplayName;

        var method = activity.GetTagItem("http.request.method") as string;
        if (activity.GetTagItem("db.system.name") is not null || activity.GetTagItem("db.system") is not null)
        {
            return activity.GetTagItem("db.operation.name") is string operation ? $"db {operation}" : "db";
        }
        if (activity.Kind == ActivityKind.Server && method is not null)
        {
            return activity.GetTagItem("http.route") is string route ? $"{method} {route}" : method;
        }
        if (activity.Kind == ActivityKind.Client && method is not null)
        {
            return activity.GetTagItem("server.address") is string host ? $"{method} {host}" : method;
        }
        return activity.Source.Name;
    }
}
