using Microsoft.Extensions.Hosting;

namespace Trynet.Api.Identity;

public static class CurrentUserStartupValidator
{

    public static bool ShouldUseStub(string environmentName) =>
        string.Equals(environmentName, Environments.Development, StringComparison.OrdinalIgnoreCase);

    public static void ValidateStubIsOnlyUsedInDevelopment(bool registeringStubCurrentUser, string environmentName)
    {
        var isDevelopment = string.Equals(environmentName, Environments.Development, StringComparison.OrdinalIgnoreCase);

        if (registeringStubCurrentUser && !isDevelopment)
        {
            throw new InvalidOperationException(
                "Vägrar starta: StubCurrentUser skulle registreras men miljön är inte Development " +
                $"(ASPNETCORE_ENVIRONMENT={environmentName}). StubCurrentUser gör alla anrop " +
                "automatiskt admin och medlem i matchningsgruppen — det är bara acceptabelt i " +
                "lokal utveckling. Registrera en riktig ICurrentUser-implementation (Entra/Easy " +
                "Auth/MSAL) för den här miljön.");
        }
    }
}
