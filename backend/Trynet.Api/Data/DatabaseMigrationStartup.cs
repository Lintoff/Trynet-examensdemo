using Azure.Identity;
using Npgsql;

namespace Trynet.Api.Data;

public static class DatabaseMigrationStartup
{
    internal const string LoginFailedMessage =
        "Kunde inte logga in mot databasen (28P01). Kontrollera användarnamn (skiftläge) och " +
        "lösenord i den konfigurerade databasanslutningen.";

    internal const string EntraLoginFailedMessage =
        "Kunde inte logga in mot databasen med webbappens identitet (28P01, Database:Authentication=Entra). " +
        "Kontrollera att rollen är skapad med pgaadauth_create_principal och att Username i " +
        "ConnectionStrings:Default är exakt rollens namn (webbappens namn), se README.md i examensdemons rot, " +
        "\"Databasen till Entra-inloggning\".";

    internal const string EntraTokenFailedMessage =
        "Kunde inte hämta en token för databasen (Database:Authentication=Entra). Kontrollera att " +
        "webbappens systemtilldelade identitet är påslagen och att AZURE_CLIENT_ID inte är satt, se " +
        "README.md i examensdemons rot, \"Databasen till Entra-inloggning\".";

    public static bool TryMigrate(
        Action migrate, ILogger logger, DatabaseAuthentication authentication = DatabaseAuthentication.Password)
    {
        try
        {
            migrate();
            return true;
        }
        catch (Exception ex) when (IsLoginFailure(ex))
        {

            if (authentication == DatabaseAuthentication.Entra) logger.LogCritical(EntraLoginFailedMessage);
            else logger.LogCritical(LoginFailedMessage);
            return false;
        }
        catch (Exception ex) when (authentication == DatabaseAuthentication.Entra && IsTokenFailure(ex))
        {

            logger.LogCritical(EntraTokenFailedMessage);
            return false;
        }
    }

    private static bool IsTokenFailure(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is AuthenticationFailedException or CredentialUnavailableException)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsLoginFailure(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.InvalidPassword })
            {
                return true;
            }
        }

        return false;
    }
}
