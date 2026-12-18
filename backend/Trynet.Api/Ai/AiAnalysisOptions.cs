using Microsoft.Extensions.Options;

namespace Trynet.Api.Ai;

public sealed class AiAnalysisOptions
{
    public const string SectionName = "Ai";

    public const int HardMaxCandidatesPerAnalysis = 25;

    public int MaxCandidatesPerAnalysis { get; set; } = 10;

    public bool IsValid() => MaxCandidatesPerAnalysis is >= 1 and <= HardMaxCandidatesPerAnalysis;

    public static IServiceCollection AddAiAnalysisOptions(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AiAnalysisOptions>()
            .Bind(configuration.GetSection(SectionName))
            .Validate(o => o.IsValid(),
                $"Ai:MaxCandidatesPerAnalysis måste vara mellan 1 och {HardMaxCandidatesPerAnalysis}.")
            .ValidateOnStart();
        return services;
    }
}
