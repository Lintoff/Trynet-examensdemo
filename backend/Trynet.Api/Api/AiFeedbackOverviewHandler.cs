using Microsoft.EntityFrameworkCore;
using Trynet.Api.Ai;
using Trynet.Api.Data;
using Trynet.Api.Identity;

namespace Trynet.Api.Api;

public sealed record AiFeedbackCommentDto(string Text, string? WrittenBy, DateTimeOffset UpdatedAt);
public sealed record AiFeedbackRatingDto(string Rating, string? RatedBy);
public sealed record AiFeedbackCandidateDto(
    string ConsultantId, string? Name, Recommendation Recommendation, string Rationale, IReadOnlyList<AiFeedbackRatingDto> Ratings);

public sealed record AiFeedbackAnalysisDto(
    Guid AnalysisId, DateTimeOffset CreatedAt, string? AssignmentTitle, string? AssignmentUrl, string ModelId, string PromptVersion,
    int CommentCount, int UpCount, int DownCount,
    IReadOnlyList<AiFeedbackCommentDto> Comments, IReadOnlyList<AiFeedbackCandidateDto> Candidates,
    string? IndividualConsultantId = null, string? IndividualName = null);

public sealed record AiFeedbackOverviewDto(int CommentCount, int UpCount, int DownCount, IReadOnlyList<AiFeedbackAnalysisDto> Analyses);

public sealed class AiFeedbackOverviewHandler(TrynetDbContext db, ICurrentUser currentUser)
{
    public async Task<IResult> ListAsync(CancellationToken ct)
    {
        if (SuperAdminAuthorization.Check(currentUser) is { } denied) return denied;

        var comments = await db.AiAnalysisComments.AsNoTracking().ToListAsync(ct);
        var ratings = await db.AiCandidateRatings.AsNoTracking().ToListAsync(ct);
        var analysisIds = comments.Select(c => c.AnalysisId).Concat(ratings.Select(r => r.AnalysisId)).Distinct().ToList();
        var analyses = await db.AiAnalyses.AsNoTracking().Include(a => a.Candidates)
            .Where(a => analysisIds.Contains(a.Id))
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(ct);

        var shownCandidates = analyses.SelectMany(a => a.Candidates.Select(c => (a.Id, c.ConsultantId))).ToHashSet();
        ratings = ratings.Where(r => shownCandidates.Contains((r.AnalysisId, r.ConsultantId))).ToList();
        var shownAnalyses = analyses.Select(a => a.Id).ToHashSet();
        comments = comments.Where(c => shownAnalyses.Contains(c.AnalysisId)).ToList();

        var assignmentIds = analyses.Select(a => a.AssignmentId).Distinct().ToList();
        var assignments = await db.Assignments.AsNoTracking()
            .Where(a => assignmentIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => new { a.Title, a.Url }, ct);
        var consultantIds = analyses.SelectMany(a => a.Candidates).Select(c => c.ConsultantId)
            .Concat(analyses.Where(a => a.SubjectConsultantId != null).Select(a => a.SubjectConsultantId!))
            .Distinct().ToList();
        var candidateNames = await db.CandidateProfiles.AsNoTracking()
            .Where(p => consultantIds.Contains(p.ConsultantId))
            .ToDictionaryAsync(p => p.ConsultantId, p => p.Name, ct);
        var userNames = await UserDisplayNames.LoadAsync(
            db, comments.Select(c => c.UserId).Concat(ratings.Select(r => r.UserId)), currentUser, ct);

        var rows = analyses.Select(a =>
        {
            var own = ratings.Where(r => r.AnalysisId == a.Id).ToList();
            var assignment = assignments.GetValueOrDefault(a.AssignmentId);
            return new AiFeedbackAnalysisDto(
                a.Id,
                a.CreatedAt,
                assignment?.Title,
                assignment?.Url,
                a.ModelId,
                a.PromptVersion,
                comments.Count(c => c.AnalysisId == a.Id),
                own.Count(r => r.Rating == AiCandidateRating.Up),
                own.Count(r => r.Rating == AiCandidateRating.Down),
                comments.Where(c => c.AnalysisId == a.Id)
                    .OrderBy(c => c.UpdatedAt)
                    .Select(c => new AiFeedbackCommentDto(c.Text, UserDisplayNames.Display(c.UserId, userNames), c.UpdatedAt))
                    .ToList(),
                a.Candidates.OrderBy(c => c.Position)
                    .Select(c => new AiFeedbackCandidateDto(
                        c.ConsultantId,
                        candidateNames.GetValueOrDefault(c.ConsultantId),
                        c.Recommendation,
                        c.Rationale,
                        own.Where(r => r.ConsultantId == c.ConsultantId)
                            .OrderBy(r => r.RatedAt)
                            .Select(r => new AiFeedbackRatingDto(
                                r.Rating == AiCandidateRating.Up ? "up" : "down", UserDisplayNames.Display(r.UserId, userNames)))
                            .ToList()))
                    .ToList(),
                a.SubjectConsultantId,
                a.SubjectConsultantId is { } subject ? candidateNames.GetValueOrDefault(subject) : null);
        }).ToList();

        return Results.Ok(new AiFeedbackOverviewDto(
            rows.Sum(r => r.CommentCount), rows.Sum(r => r.UpCount), rows.Sum(r => r.DownCount), rows));
    }
}
