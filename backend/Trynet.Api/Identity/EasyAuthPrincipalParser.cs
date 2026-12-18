using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Trynet.Api.Identity;

public sealed record EasyAuthIdentity(string ObjectId, string DisplayName, string? Email);

public static class EasyAuthPrincipalParser
{
    public const string PrincipalIdHeader = "X-MS-CLIENT-PRINCIPAL-ID";
    public const string PrincipalNameHeader = "X-MS-CLIENT-PRINCIPAL-NAME";
    public const string PrincipalHeader = "X-MS-CLIENT-PRINCIPAL";

    private static readonly string[] EmailClaimTypes =
    [
        "email",
        "preferred_username",
        "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress",
        "upn",
        "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/upn",
    ];

    private static readonly string[] NameClaimTypes =
    [
        "name",
        "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name",
    ];

    public static bool IsAuthEnabled(string? websiteAuthEnabled) =>
        bool.TryParse(websiteAuthEnabled, out var enabled) && enabled;

    public static EasyAuthIdentity? Parse(IHeaderDictionary headers, bool authEnabled)
    {
        if (!authEnabled)
        {
            return null;
        }

        var objectId = headers[PrincipalIdHeader].ToString().Trim();
        if (objectId.Length == 0)
        {
            return null;
        }

        var principalName = headers[PrincipalNameHeader].ToString().Trim();
        var claims = ReadClaims(headers[PrincipalHeader].ToString());

        var displayName = FirstClaim(claims, NameClaimTypes) ?? principalName;

        var email = FirstClaim(claims, EmailClaimTypes)
            ?? (principalName.Contains('@') ? principalName : null);

        return new EasyAuthIdentity(objectId, displayName, email);
    }

    private static string? FirstClaim(IReadOnlyList<(string Type, string Value)> claims, string[] types)
    {
        foreach (var type in types)
        {
            foreach (var (claimType, value) in claims)
            {
                if (string.Equals(claimType, type, StringComparison.OrdinalIgnoreCase) && value.Trim().Length > 0)
                {
                    return value.Trim();
                }
            }
        }

        return null;
    }

    private static IReadOnlyList<(string Type, string Value)> ReadClaims(string encodedPrincipal)
    {
        if (string.IsNullOrWhiteSpace(encodedPrincipal))
        {
            return [];
        }

        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(encodedPrincipal.Trim()));
            using var document = JsonDocument.Parse(json);

            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("claims", out var claimsElement)
                || claimsElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var result = new List<(string, string)>();
            foreach (var claim in claimsElement.EnumerateArray())
            {
                if (claim.ValueKind == JsonValueKind.Object
                    && claim.TryGetProperty("typ", out var typ) && typ.ValueKind == JsonValueKind.String
                    && claim.TryGetProperty("val", out var val) && val.ValueKind == JsonValueKind.String)
                {
                    result.Add((typ.GetString()!, val.GetString()!));
                }
            }

            return result;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return [];
        }
    }
}
