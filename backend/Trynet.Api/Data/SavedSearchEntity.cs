namespace Trynet.Api.Data;

public class SavedSearchEntity
{
    public const int NameMaxLength = 100;
    public const int QueryMaxLength = 8000;

    public const int MaxPerUser = 50;

    public Guid Id { get; set; }

    public required string UserId { get; set; }

    public string? Name { get; set; }

    public required string Query { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
