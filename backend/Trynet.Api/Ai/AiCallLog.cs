using Trynet.Api.Telemetry;
namespace Trynet.Api.Ai;

public static class AiCallLog
{
    public static void LogCall(
        ILogger logger,
        Guid assignmentId,
        int candidateCount,
        AiResponseStamp stamp,
        long elapsedMilliseconds)
    {
        logger.LogInformation(
            "AI-anrop för uppdrag {AssignmentId}: {CandidateCount} kandidater, modell {ModelId}, " +
            "prompt {PromptVersion}, {InputTokens} token in, {OutputTokens} token ut, " +
            "{ReasoningTokens} resonemangstoken, {ElapsedMilliseconds} ms.",
            assignmentId,
            candidateCount,
            stamp.ModelId,
            stamp.PromptVersion,
            stamp.Usage.InputTokens,
            stamp.Usage.OutputTokens,
            stamp.Usage.ReasoningTokens is int tokens ? tokens : (object)"okänt",
            elapsedMilliseconds);
        TrynetTelemetry.RecordAiTokens(stamp.PromptVersion, stamp.Usage.InputTokens, stamp.Usage.OutputTokens, stamp.Usage.ReasoningTokens);
    }
}
