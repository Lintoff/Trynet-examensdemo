using Azure.Core;
using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Trynet.Api.Data;

public enum DatabaseAuthentication
{

    Password,

    Entra,
}

public static class DatabaseRegistration
{
    public const string AuthenticationKey = "Database:Authentication";

    internal const string EntraTokenScope = "https://ossrdbms-aad.database.windows.net/.default";

    internal static readonly TimeSpan TokenRefreshInterval = TimeSpan.FromMinutes(55);
    internal static readonly TimeSpan TokenRetryInterval = TimeSpan.FromSeconds(30);

    public static DatabaseAuthentication AddTrynetDatabase(
        IServiceCollection services, IConfiguration configuration, TokenCredential? entraCredential = null)
    {
        var authentication = ParseAuthentication(configuration[AuthenticationKey]);
        var connectionString = configuration.GetConnectionString("Default");
        Validate(authentication, connectionString);

        if (authentication == DatabaseAuthentication.Entra)
        {

            var credential = entraCredential ?? new DefaultAzureCredential();
            services.AddDbContext<TrynetDbContext>(options =>
                options.UseNpgsql(connectionString, npgsql => npgsql.ConfigureDataSource(dataSource =>
                        dataSource.UsePeriodicPasswordProvider(
                            (_, ct) => GetEntraTokenAsync(credential, ct),
                            TokenRefreshInterval,
                            TokenRetryInterval)))
                    .UseSnakeCaseNamingConvention());
        }
        else
        {
            services.AddDbContext<TrynetDbContext>(options =>
                options.UseNpgsql(connectionString)
                    .UseSnakeCaseNamingConvention());
        }

        return authentication;
    }

    public static DatabaseAuthentication ParseAuthentication(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DatabaseAuthentication.Password;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "password" => DatabaseAuthentication.Password,
            "entra" => DatabaseAuthentication.Entra,
            _ => throw new InvalidOperationException(
                $"Vägrar starta: {AuthenticationKey} har ett okänt värde. Tillåtna värden: Password, Entra."),
        };
    }

    public static void Validate(DatabaseAuthentication authentication, string? connectionString)
    {
        if (authentication != DatabaseAuthentication.Entra)
        {
            return;
        }

        NpgsqlConnectionStringBuilder builder;
        try
        {
            builder = new NpgsqlConnectionStringBuilder(connectionString ?? "");
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                "Vägrar starta: ConnectionStrings:Default går inte att tolka (Database:Authentication=Entra).");
        }

        if (!string.IsNullOrEmpty(builder.Password) || !string.IsNullOrEmpty(builder.Passfile))
        {
            throw new InvalidOperationException(
                "Vägrar starta: Database:Authentication=Entra, men ConnectionStrings:Default innehåller ett " +
                "lösenord. Ta bort Password ur anslutningssträngen — med Entra hämtas en token i stället.");
        }

        if (string.IsNullOrWhiteSpace(builder.Username))
        {
            throw new InvalidOperationException(
                "Vägrar starta: Database:Authentication=Entra kräver Username i ConnectionStrings:Default " +
                "(databasrollens namn, samma som webbappens namn).");
        }
    }

    internal static async ValueTask<string> GetEntraTokenAsync(TokenCredential credential, CancellationToken ct)
    {
        var token = await credential.GetTokenAsync(new TokenRequestContext([EntraTokenScope]), ct);
        return token.Token;
    }
}
