using System.Net;
using System.Net.Sockets;

namespace Trynet.Api.Sources.Manual;

public static class PublicUrlGuard
{
    public const int MaxUrlLength = 500;

    private static readonly string[] BlockedHostSuffixes = [".localhost", ".internal", ".local", ".azurewebsites.net", ".windows.net"];

    private static readonly IPAddress AzureWireServer = IPAddress.Parse("168.63.129.16");

    public static bool TryParse(string? input, out Uri uri, out string error)
    {
        uri = null!;
        error = "";
        var text = input?.Trim() ?? "";
        if (text.Length == 0)
        {
            error = "Skriv en länk till annonsen.";
            return false;
        }

        if (text.Length > MaxUrlLength)
        {
            error = $"Länken är för lång (högst {MaxUrlLength} tecken).";
            return false;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var parsed) || !IsAllowed(parsed))
        {
            error = "Länken måste vara en vanlig webbadress som börjar med https:// eller http://.";
            return false;
        }

        uri = parsed;
        return true;
    }

    public static bool IsAllowed(Uri uri) =>
        uri.IsAbsoluteUri
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.Port is 80 or 443
        && string.IsNullOrEmpty(uri.UserInfo)
        && !IsBlockedHost(uri);

    private static bool IsBlockedHost(Uri uri)
    {
        var host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        if (host.Length == 0 || host == "localhost" || !host.Contains('.') && uri.HostNameType == UriHostNameType.Dns)
        {
            return true;
        }

        if (BlockedHostSuffixes.Any(suffix => host.EndsWith(suffix, StringComparison.Ordinal)))
        {
            return true;
        }

        return IPAddress.TryParse(uri.HostNameType == UriHostNameType.IPv6 ? host.Trim('[', ']') : host, out var address)
            && !IsPublicAddress(address);
    }

    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return !(b[0] == 0
                || b[0] == 10
                || b[0] == 127
                || b[0] == 100 && b[1] >= 64 && b[1] <= 127
                || b[0] == 169 && b[1] == 254
                || b[0] == 172 && b[1] >= 16 && b[1] <= 31
                || b[0] == 192 && b[1] == 0 && b[2] == 0
                || b[0] == 192 && b[1] == 0 && b[2] == 2
                || b[0] == 192 && b[1] == 168
                || b[0] == 198 && (b[1] == 18 || b[1] == 19)
                || b[0] == 198 && b[1] == 51 && b[2] == 100
                || b[0] == 203 && b[1] == 0 && b[2] == 113
                || b[0] >= 224
                || address.Equals(AzureWireServer));
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = address.GetAddressBytes();

            var global = (b[0] & 0xE0) == 0x20;
            var documentation = b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0D && b[3] == 0xB8;
            var tunnel = b[0] == 0x20 && b[1] == 0x02 || b[0] == 0x20 && b[1] == 0x01 && b[2] == 0 && b[3] == 0;
            return global && !documentation && !tunnel;
        }

        return false;
    }

    public static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        AutomaticDecompression = DecompressionMethods.All,
        ConnectTimeout = TimeSpan.FromSeconds(5),
        ConnectCallback = ConnectToPublicAddressAsync,
    };

    internal static async ValueTask<Stream> ConnectToPublicAddressAsync(SocketsHttpConnectionContext context, CancellationToken ct)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, ct);
        var allowed = addresses.Where(IsPublicAddress).ToArray();
        if (allowed.Length == 0 || allowed.Length != addresses.Length)
        {

            throw new BlockedAddressException();
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

public sealed class BlockedAddressException() : IOException("Adressen är inte en publik webbadress.");
