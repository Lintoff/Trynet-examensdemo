namespace Trynet.Api.Ai;

public sealed class AiResponseInvalidException(AiResponseInvalidReason reason) : Exception(
    $"AI-svaret är inkonsekvent: {reason}.")
{
    public AiResponseInvalidReason Reason { get; } = reason;
}
