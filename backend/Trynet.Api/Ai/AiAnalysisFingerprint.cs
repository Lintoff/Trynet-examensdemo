using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Trynet.Api.Data;

namespace Trynet.Api.Ai;

public sealed record AiAnalysisIdentity(string Value)
{

    public static AiAnalysisIdentity Fake { get; } = new("fejk@inspelad-v1 inspelad-v1");

    public static AiAnalysisIdentity ForFoundry(AiFoundryOptions options) =>
        new($"{new ModelId(options.Deployment, options.ModelVersion ?? "")} {MatchPromptBuilder.Current.PromptVersion}");
}

public static class AiAnalysisFingerprint
{
    public static string Compute(AiAnalysisIdentity identity, Assignment assignment, IReadOnlyList<MaskedCandidate> candidates)
    {
        var input = new
        {
            identity = identity.Value,
            title = assignment.Title,
            location = assignment.Location,
            description = assignment.Description,
            candidates = candidates.Select(c => new
            {
                id = c.Alias,
                name = c.Name,
                location = c.Location,
                skills = c.Skills,
                work = c.MaskedWorkExperiences?.Select(w => new[] { w.Title, w.Company, w.Period }),
                educations = c.MaskedEducations,
                certificates = c.MaskedCertificates,
                profile = c.MaskedProfile,
                cv = c.MaskedCvText,
            }),
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(input))));
    }
}
