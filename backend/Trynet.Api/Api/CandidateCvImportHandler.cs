using Microsoft.EntityFrameworkCore;
using Trynet.Api.Ai;
using Trynet.Api.Ai.CvImport;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;
using Trynet.Api.Identity;
using Trynet.Api.Events;

namespace Trynet.Api.Api;

public sealed class CandidateCvImportHandler(
    TrynetDbContext db,
    ICurrentUser currentUser,
    ICompetenceVocabulary vocabulary,
    ICvExtractionClient client,
    ResolvedAiClientKind aiClientKind,
    ILogger<CandidateCvImportHandler> logger,
    TimeProvider? timeProvider = null,
    TrynetEventRecorder? events = null)
{
    public async Task<IResult> HandleAsync(HttpRequest request, CancellationToken ct)
    {
        if (AdminAuthorization.Check(currentUser) is { } denied) return denied;
        return await ReadAsync(request, ct);
    }

    public async Task<IResult> HandleOwnAsync(HttpRequest request, CandidateOwnProfileHandler ownProfile, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        if (await ownProfile.HasProfileAsync(ct)) return CandidateProfileWriter.OwnProfileExists();
        return await ReadAsync(request, ct);
    }

    private async Task<IResult> ReadAsync(HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType) return Results.BadRequest("Välj en fil att läsa in.");
        var form = await request.ReadFormAsync(ct);
        var file = form.Files.Count == 1 ? form.Files[0] : null;
        if (file is null || file.Length == 0) return Results.BadRequest("Välj en fil att läsa in.");
        if (file.Length > CvTextExtractor.MaxFileBytes) return Results.BadRequest("Filen är för stor. Högst 10 MB.");

        string text;
        try
        {
            await using var stream = file.OpenReadStream();
            text = CvTextExtractor.Extract(stream, file.FileName);
        }
        catch (CvFileException ex)
        {
            return Results.BadRequest(ex.Message);
        }

        var masked = CandidateMasker.MaskContactDetails(text);
        var terms = vocabulary.Entries.Select(e => e.Term).ToList();
        CvExtraction extraction;
        try
        {
            (extraction, _) = await client.ExtractAsync(masked, terms, ct);
        }
        catch (AiClientException ex)
        {

            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.AiCvFailed)
                { Function = TrynetEventFunctions.Cv }.From(ex), null,
                "CV-inläsningen med AI misslyckades, HTTP-status {HttpStatus}.", ex.HttpStatus);
            return Results.Json(new { message = "AI:n kunde inte läsa CV:t just nu. Försök igen om en stund." },
                statusCode: StatusCodes.Status502BadGateway);
        }

        var termIdsByName = await db.VocabularyTerms.AsNoTracking().ToDictionaryAsync(t => t.Name, t => t.Id, StringComparer.Ordinal, ct);
        var today = DateOnly.FromDateTime((timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        var draft = CvDraftBuilder.Build(extraction, vocabulary, termIdsByName, today, aiClientKind == ResolvedAiClientKind.Fake);
        logger.LogInformation(
            "CV inläst med AI: {TermCount} kompetenser, {NewTermCount} nya, {WorkCount} anställningar, {UncertainCount} osäkra punkter.",
            draft.TermIds.Count, draft.NewTerms.Count, draft.WorkExperiences.Count, draft.Uncertain.Count);
        return Results.Ok(draft);
    }
}
