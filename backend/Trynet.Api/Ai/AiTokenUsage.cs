namespace Trynet.Api.Ai;

public sealed record AiTokenUsage(int InputTokens, int OutputTokens, int? ReasoningTokens = null);
