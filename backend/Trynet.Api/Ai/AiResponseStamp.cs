namespace Trynet.Api.Ai;

public sealed record AiResponseStamp(
    ModelId ModelId,
    string PromptVersion,
    string? ReasoningEffort,
    AiTokenUsage Usage);
