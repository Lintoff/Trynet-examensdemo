using Trynet.Api.Matching;

namespace Trynet.Api.Ai.CvImport;

public sealed class FakeCvExtractionClient(AssignmentTermMatcher termMatcher) : ICvExtractionClient
{
    public Task<(CvExtraction Extraction, AiResponseStamp Stamp)> ExtractAsync(
        string maskedCvText, IReadOnlyList<string> vocabularyTerms, CancellationToken ct)
    {
        var name = maskedCvText.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
        var extraction = new CvExtraction(
            name,
            termMatcher.Match(name, maskedCvText, null),
            [],
            [],
            [],
            "",
            "Testsvar från fejkad klient: namnet är CV:ts första rad och kompetenserna är de som finns i kompetenslistan. Arbetslivserfarenhet, utbildning, certifikat och fritext fylls inte i.",
            ["Arbetslivserfarenhet, utbildning, certifikat och fritext (fejkad klient)."]);
        return Task.FromResult((extraction, new AiResponseStamp(new ModelId("fejk", "inspelad-v1"), CvExtractPrompt.Version, null, new AiTokenUsage(0, 0))));
    }
}
