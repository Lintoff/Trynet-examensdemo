using Trynet.Api.Identity;

namespace Trynet.Api.Ai;

public enum ResolvedAiClientKind
{
    Fake,
    Foundry,
}

public static class AiClientRegistration
{
    public static ResolvedAiClientKind Resolve(AiFoundryOptions options)
    {
        var endpointSet = !string.IsNullOrWhiteSpace(options.Endpoint);
        var modelVersionSet = !string.IsNullOrWhiteSpace(options.ModelVersion);

        if (!endpointSet && !modelVersionSet)
        {
            return ResolvedAiClientKind.Fake;
        }

        if (!endpointSet || !modelVersionSet)
        {
            throw new InvalidOperationException(
                "Ofullständig Foundry-konfiguration: Ai:Foundry:Endpoint och Ai:Foundry:ModelVersion " +
                "måste båda anges tillsammans, eller ingetdera (då körs den fejkade klienten).");
        }

        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Ai:Foundry:Endpoint måste vara en giltig https-URL.");
        }

        return ResolvedAiClientKind.Foundry;
    }

    public static void ValidateEnvironment(ResolvedAiClientKind kind, string environmentName)
    {
        var allowsFake = string.Equals(environmentName, Environments.Development, StringComparison.OrdinalIgnoreCase)
            || TrynetEnvironments.IsTest(environmentName);

        if (kind == ResolvedAiClientKind.Fake && !allowsFake)
        {
            throw new InvalidOperationException(
                $"Vägrar starta: AI-klienten skulle bli den fejkade (FakeAiClient) i miljön \"{environmentName}\". " +
                "Den är bara tillåten i Development och Test. Sätt Ai:Foundry:Endpoint och " +
                "Ai:Foundry:ModelVersion (app settings Ai__Foundry__Endpoint och Ai__Foundry__ModelVersion).");
        }
    }
}
