namespace Trynet.Api.Ai;

public sealed class AiFoundryOptions
{
    public const string SectionName = "Ai:Foundry";

    public string? Endpoint { get; set; }

    public string Deployment { get; set; } = "gpt-5.4-mini";

    public string? ModelVersion { get; set; }

    public string ReasoningEffort { get; set; } = "medium";

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(90);
}
