namespace Trynet.Api.Data;

public static class NoticeKinds
{

    public const string Version = "version";

    public const string Broadcast = "broadcast";

    public const string Comment = "comment";

    public const string OwnProfile = "own-profile";

    public const string TrynetFeedback = "trynet-feedback";

    public const string Recommended = "recommended";

    public const string Event = "event";
}

public static class NoticeAudiences
{
    public const string All = "all";

    public const string Admin = "admin";
    public const string SuperAdmin = "superadmin";
}

public class NoticeEntity
{
    public const int TextMaxLength = 500;
    public const int VersionMaxLength = 20;

    public Guid Id { get; set; }
    public required string Kind { get; set; }
    public required string Audience { get; set; }

    public string? Version { get; set; }

    public DateOnly? VersionDate { get; set; }

    public string? Text { get; set; }

    public DateTimeOffset PublishAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public string? CreatedBy { get; set; }
    public Guid? AnalysisId { get; set; }
    public Guid? CandidateProfileId { get; set; }

    public bool ProfileCreated { get; set; }

    public int? AssignmentCount { get; set; }

    public Guid? EventId { get; set; }
}

public class NoticeReadEntity
{

    public required string UserId { get; set; }
    public DateTimeOffset LastOpenedAt { get; set; }
}
