namespace Trynet.Api.Sources;

public sealed class AssignmentFetchOptions
{
    public const string SectionName = "AssignmentFetch";

    public bool Enabled { get; set; } = true;

    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(6);

    public int FailureAlertThreshold { get; set; } = 3;

    public TimeSpan InitialDelay { get; set; } = TimeSpan.FromSeconds(30);
}
