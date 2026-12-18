namespace Trynet.Api.Data;

public class TrynetFeedbackEntity
{
    public const int TextMaxLength = 2000;

    public Guid Id { get; set; }
    public required string Text { get; set; }

    public required string UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
