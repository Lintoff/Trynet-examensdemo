namespace Trynet.Api.Data;

public class JobRunEntity
{
    public const int JobNameMaxLength = 64;

    public required string JobName { get; set; }

    public DateOnly RunDate { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public int ProfileCount { get; set; }

    public int NewAnalysisCount { get; set; }

    public int ExistingAnalysisCount { get; set; }

    public int FailureCount { get; set; }

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }
}
