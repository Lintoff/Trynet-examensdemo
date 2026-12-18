using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record AiRatingRequest(string? Rating);
public sealed record AiRatingDto(string ConsultantId, string Rating, DateTimeOffset RatedAt);
public sealed record AiCommentRequest(string? Text);

public sealed class AiAnalysisFeedbackHandler(TrynetDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public async Task<IResult> SetRatingAsync(Guid analysisId, string consultantId, AiRatingRequest request, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        if (ParseRating(request.Rating) is not { } rating)
            return Results.BadRequest("Betyget måste vara \"up\" eller \"down\".");
        if (!await CandidateInAnalysisAsync(analysisId, consultantId, ct)) return Results.NotFound();

        var userId = currentUser.UserId;
        var now = timeProvider.GetUtcNow();
        for (var attempt = 0; ; attempt++)
        {
            var row = await db.AiCandidateRatings.SingleOrDefaultAsync(
                r => r.AnalysisId == analysisId && r.ConsultantId == consultantId && r.UserId == userId, ct);
            if (row is null)
            {
                row = new AiCandidateRatingEntity { AnalysisId = analysisId, ConsultantId = consultantId, UserId = userId };
                db.AiCandidateRatings.Add(row);
            }
            row.Rating = rating;
            row.RatedAt = now;
            try
            {
                await db.SaveChangesAsync(ct);
                return Results.Ok(new AiRatingDto(consultantId, FormatRating(rating), now));
            }
            catch (DbUpdateException) when (attempt == 0)
            {

                db.ChangeTracker.Clear();
            }
        }
    }

    public async Task<IResult> RemoveRatingAsync(Guid analysisId, string consultantId, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        if (!await CandidateInAnalysisAsync(analysisId, consultantId, ct)) return Results.NotFound();
        await RemoveAsync(await db.AiCandidateRatings.FindAsync([analysisId, consultantId, currentUser.UserId], ct), ct);
        return Results.NoContent();
    }

    public async Task<IResult> SaveCommentAsync(Guid analysisId, AiCommentRequest request, CancellationToken ct)
    {
        if (UserAuthorization.Check(currentUser) is { } denied) return denied;
        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return Results.BadRequest("Skriv en kommentar.");
        if (text.Length > AiAnalysisCommentEntity.TextMaxLength)
            return Results.BadRequest($"Kommentaren får vara högst {AiAnalysisCommentEntity.TextMaxLength} tecken.");
        if (!await CanAccessAnalysisAsync(analysisId, ct)) return Results.NotFound();

        var now = timeProvider.GetUtcNow();
        db.AiAnalysisComments.Add(new AiAnalysisCommentEntity
        {
            Id = Guid.NewGuid(), AnalysisId = analysisId, UserId = currentUser.UserId, Text = text, UpdatedAt = now,
        });

        db.Notices.Add(NoticeHandler.CommentNotice(analysisId, currentUser.UserId, now));
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private async Task RemoveAsync(object? row, CancellationToken ct)
    {
        if (row is null) return;
        db.Remove(row);

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
    }

    private async Task<bool> CandidateInAnalysisAsync(Guid analysisId, string consultantId, CancellationToken ct) =>
        await CanAccessAnalysisAsync(analysisId, ct)
        && await db.AiAnalysisCandidates.AnyAsync(c => c.AnalysisId == analysisId && c.ConsultantId == consultantId, ct);

    private Task<bool> CanAccessAnalysisAsync(Guid analysisId, CancellationToken ct)
    {
        var admin = currentUser.IsAdmin;
        var userId = currentUser.UserId;
        return db.AiAnalyses.AnyAsync(a => a.Id == analysisId && (admin || (!a.IncludesSubcontractors
            && !a.Candidates.Any(c => db.CandidateProfiles.Any(p => p.ConsultantId == c.ConsultantId && p.IsSubcontractor))
            && (a.SubjectConsultantId == null
                || db.CandidateProfiles.Any(p => p.ConsultantId == a.SubjectConsultantId && p.OwnerUserId == userId)))), ct);
    }

    private static AiCandidateRating? ParseRating(string? rating) => rating?.Trim().ToLowerInvariant() switch
    {
        "up" => AiCandidateRating.Up,
        "down" => AiCandidateRating.Down,
        _ => null,
    };

    internal static string FormatRating(AiCandidateRating rating) => rating == AiCandidateRating.Up ? "up" : "down";
}
