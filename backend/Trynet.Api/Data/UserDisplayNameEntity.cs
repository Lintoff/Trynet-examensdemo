namespace Trynet.Api.Data;

public class UserDisplayNameEntity
{
    public const int DisplayNameMaxLength = 200;

    public required string UserId { get; set; }

    public required string DisplayName { get; set; }

    public Guid AccountKey { get; set; } = Guid.NewGuid();

    public DateTimeOffset UpdatedAt { get; set; }
}
