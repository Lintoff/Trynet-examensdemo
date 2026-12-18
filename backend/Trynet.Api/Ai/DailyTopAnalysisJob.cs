using System.Diagnostics;
using Trynet.Api.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trynet.Api.Api;
using Trynet.Api.Candidates;
using Trynet.Api.Data;
using Trynet.Api.Matching;
using Trynet.Api.Events;

namespace Trynet.Api.Ai;

public sealed class TopAnalysisJobOptions
{
    public const string SectionName = "TopAnalysisJob";

    public bool Enabled { get; set; } = true;

    public TimeSpan RunAt { get; set; } = new(6, 30, 0);

    public int MinMatchingCompetences { get; set; } = 4;

    public bool IsValid() => RunAt >= TimeSpan.Zero && RunAt < TimeSpan.FromDays(1) && MinMatchingCompetences >= 1;

    public static IServiceCollection AddTopAnalysisJobOptions(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TopAnalysisJobOptions>()
            .Bind(configuration.GetSection(SectionName))
            .Validate(o => o.IsValid(),
                "TopAnalysisJob:RunAt måste vara ett klockslag (00:00–23:59) och TopAnalysisJob:MinMatchingCompetences minst 1.")
            .ValidateOnStart();
        return services;
    }
}

public sealed class DailyTopAnalysisJob(
    TrynetDbContext db,
    TopAssignmentsSelector selector,
    IndividualAiAnalysisService analyses,
    AssignmentFunnel funnel,
    IOptions<TopAnalysisJobOptions> options,
    TimeProvider timeProvider,
    ILogger<DailyTopAnalysisJob> logger,
    TrynetEventRecorder? events = null)
{
    public const string JobName = "daily-top-analysis";

    public const string RequestedBy = "system";

    private static readonly TimeZoneInfo Sweden = TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm");

    public static DateOnly? DueDate(DateTimeOffset now, TimeSpan runAt)
    {
        var local = TimeZoneInfo.ConvertTime(now, Sweden);
        if (local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return null;
        return local.TimeOfDay >= runAt ? DateOnly.FromDateTime(local.DateTime) : null;
    }

    public async Task<bool> RunIfDueAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        if (DueDate(now, options.Value.RunAt) is not { } runDate) return false;
        if (!await TryClaimAsync(runDate, now, ct)) return false;

        var candidates = await DatabaseCandidateReader.ReadAllActiveWithoutUserAsync(db, timeProvider, ct);
        var counts = await AnalyzeAllAsync(candidates, ct);

        var run = await db.JobRuns.SingleAsync(r => r.JobName == JobName && r.RunDate == runDate, ct);
        run.FinishedAt = timeProvider.GetUtcNow();
        run.ProfileCount = counts.Profiles;
        run.NewAnalysisCount = counts.New;
        run.ExistingAnalysisCount = counts.Existing;
        run.FailureCount = counts.Failures;
        run.InputTokens = counts.InputTokens;
        run.OutputTokens = counts.OutputTokens;
        await db.SaveChangesAsync(ct);

        TrynetTelemetry.Count(TrynetTelemetry.TopAnalyses, counts.New, "nya");
        TrynetTelemetry.Count(TrynetTelemetry.TopAnalyses, counts.Existing, "fanns_redan");
        TrynetTelemetry.Count(TrynetTelemetry.TopAnalyses, counts.Failures, "fel");
        Activity.Current?.SetTag(TrynetTelemetry.Attributes.Count, counts.New);

        logger.LogInformation(
            "Dagliga topp 10-analyser för {RunDate}: {Profiles} profiler, {New} nya analyser, {Existing} fanns redan, " +
            "{Failures} fel, {InputTokens} token in, {OutputTokens} token ut, {Notices} notiser.",
            runDate, counts.Profiles, counts.New, counts.Existing, counts.Failures, counts.InputTokens, counts.OutputTokens, counts.Notices);

        await CountFunnelAsync(candidates, ct);
        return true;
    }

    private async Task CountFunnelAsync(IReadOnlyList<Candidate> candidates, CancellationToken ct)
    {
        var started = timeProvider.GetTimestamp();
        try
        {
            TrynetTelemetry.RecordFunnel(await funnel.CountAsync(candidates, ct));
            logger.LogInformation("Tratten räknades på {ElapsedMilliseconds} ms.",
                (long)timeProvider.GetElapsedTime(started).TotalMilliseconds);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.DailyFunnelFailed) { Reason = ex.GetType().Name }, null,
                "Tratten kunde inte räknas ({ErrorType}).", ex.GetType().Name);
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private async Task<bool> TryClaimAsync(DateOnly runDate, DateTimeOffset now, CancellationToken ct)
    {
        if (await db.JobRuns.AnyAsync(r => r.JobName == JobName && r.RunDate == runDate, ct)) return false;
        db.JobRuns.Add(new JobRunEntity { JobName = JobName, RunDate = runDate, StartedAt = now });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {

            db.ChangeTracker.Clear();
            return false;
        }
    }

    private async Task<Counts> AnalyzeAllAsync(IReadOnlyList<Candidate> candidates, CancellationToken ct)
    {
        var counts = new Counts();
        counts.Profiles = candidates.Count;
        var minimum = options.Value.MinMatchingCompetences;

        foreach (var candidate in candidates)
        {
            IReadOnlyList<TopAssignment> strong;
            try
            {
                strong = (await selector.SelectAsync(candidate, ct)).Where(t => t.Score.Total >= minimum).ToList();
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {

                counts.Failures++;
                await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.DailyTopFailed)
                    { ConsultantId = candidate.Id, Reason = ex.GetType().Name }, null,
                    "Topp 10 kunde inte räknas för konsult {ConsultantId} ({ErrorType}).", candidate.Id, ex.GetType().Name);
                continue;
            }

            var recommended = 0;
            foreach (var top in strong)
            {
                try
                {
                    var assignment = await db.Assignments.AsNoTracking().SingleAsync(a => a.Id == top.Assignment.Id, ct);
                    var outcome = await analyses.RunAsync(candidate, assignment, top.Score.Total, RequestedBy, ct);
                    if (outcome.Reused) counts.Existing++;
                    else if (outcome.Saved)
                    {
                        counts.New++;
                        if (outcome.Analysis.Candidates.Any(c => c.ConsultantId == candidate.Id && c.Recommendation == Recommendation.Recommended))
                            recommended++;
                    }
                    else counts.Failures++;
                    counts.InputTokens += outcome.Usage?.InputTokens ?? 0;
                    counts.OutputTokens += outcome.Usage?.OutputTokens ?? 0;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    counts.Failures++;
                    await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.DailyAnalysisFailed)
                        { AssignmentId = top.Assignment.Id, ConsultantId = candidate.Id }.From(ex), null,
                        "Den dagliga analysen misslyckades för uppdrag {AssignmentId} ({ErrorType}).", top.Assignment.Id, ex.GetType().Name);
                }
                finally
                {

                    db.ChangeTracker.Clear();
                }
            }

            if (recommended > 0 && await TryAddRecommendedNoticeAsync(candidate.Id, recommended, ct)) counts.Notices++;
        }

        return counts;
    }

    private async Task<bool> TryAddRecommendedNoticeAsync(string consultantId, int count, CancellationToken ct)
    {
        try
        {
            var profileId = await db.CandidateProfiles.AsNoTracking().Where(p => p.ConsultantId == consultantId)
                .Select(p => (Guid?)p.Id).SingleOrDefaultAsync(ct);
            if (profileId is null) return false;
            db.Notices.Add(NoticeHandler.RecommendedNotice(profileId.Value, count, timeProvider.GetUtcNow()));
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.DailyNoticeFailed)
                { ConsultantId = consultantId, Reason = ex.GetType().Name }, null,
                "Notisen om rekommenderade uppdrag kunde inte sparas för konsult {ConsultantId} ({ErrorType}).", consultantId, ex.GetType().Name);
            return false;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private sealed class Counts
    {
        public int Profiles, New, Existing, Failures, Notices;
        public long InputTokens, OutputTokens;
    }
}
