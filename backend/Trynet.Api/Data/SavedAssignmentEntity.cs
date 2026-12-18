namespace Trynet.Api.Data;

public class SavedAssignmentEntity
{
    public const int UserIdMaxLength = 128;

    public required string UserId { get; set; }

    public Guid AssignmentId { get; set; }

    public DateTimeOffset SavedAt { get; set; }
}
