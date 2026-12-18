using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Identity;
using Trynet.Api.Data;
using Trynet.Api.Events;

namespace Trynet.Api.Ai;

public sealed class FoundryAiClient(
    HttpClient httpClient,
    TokenCredential credential,
    AiFoundryOptions options,
    MatchPromptBuilder promptBuilder,
    ILogger<FoundryAiClient> logger,
    TrynetEventRecorder? events = null) : IAiClient
{
    private static readonly string[] Scopes = ["https://cognitiveservices.azure.com/.default"];

    public async Task<MatchVerdict> EvaluateAsync(
        Assignment assignment, IReadOnlyList<MaskedCandidate> candidates, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var aliases = candidates.Select(c => c.Alias).ToList();

        var token = await GetAccessTokenAsync(ct);
        var requestBody = BuildRequestBody(assignment, candidates, aliases);

        using var request = new HttpRequestMessage(HttpMethod.Post, "openai/v1/chat/completions")
        {
            Content = JsonContent.Create(requestBody),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await SendAsync(request, ct);
        var (stamp, verdict) = await ParseResponseAsync(response, aliases, ct);

        AiCallLog.LogCall(logger, assignment.Id, candidates.Count, stamp, stopwatch.ElapsedMilliseconds);

        return verdict;
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken ct)
    {
        try
        {
            var token = await credential.GetTokenAsync(new TokenRequestContext(Scopes), ct);
            return token.Token;
        }
        catch (Exception ex) when (ex is CredentialUnavailableException or AuthenticationFailedException)
        {

            LogAuthHint(null);
            throw new AiClientException(
                "Kunde inte hämta ett Entra ID-token för Foundry. Kontrollera PIM-rollen och az login.");
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await httpClient.SendAsync(request, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiClientException("Foundry svarade inte inom tidsgränsen.");
        }
    }

    private async Task<(AiResponseStamp Stamp, MatchVerdict Verdict)> ParseResponseAsync(
        HttpResponseMessage response, IReadOnlyList<string> aliases, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                LogAuthHint((int)response.StatusCode);
            }

            throw new AiClientException($"Foundry svarade med HTTP {(int)response.StatusCode}.", (int)response.StatusCode);
        }

        FoundryChatCompletionResponse? body;
        try
        {
            body = await response.Content.ReadFromJsonAsync<FoundryChatCompletionResponse>(ct);
        }
        catch (System.Text.Json.JsonException)
        {
            throw new AiClientException("Foundry-svarets kuvert gick inte att tolka som JSON.");
        }

        if (body is null)
        {
            throw new AiClientException("Foundry-svarets kuvert gick inte att tolka som JSON.");
        }

        var choice = body.Choices?.FirstOrDefault()
            ?? throw new AiClientException("Foundry-svaret innehöll inget choices-element.");

        if (string.Equals(choice.FinishReason, "content_filter", StringComparison.Ordinal))
        {
            throw new AiClientException("Foundry avvisade svaret på grund av sitt innehållsfilter.");
        }

        if (body.Model is null || !body.Model.Contains(options.ModelVersion!, StringComparison.Ordinal))
        {
            throw new AiClientException(
                $"Foundry svarade med en oväntad modellversion (förväntade att hitta " +
                $"'{options.ModelVersion}' i svarets modellfält).");
        }

        var content = choice.Message?.Content
            ?? throw new AiClientException("Foundry-svaret saknade innehåll i meddelandet.");

        var stamp = new AiResponseStamp(
            new ModelId(options.Deployment, options.ModelVersion!),
            promptBuilder.PromptVersion,
            options.ReasoningEffort,
            new AiTokenUsage(
                body.Usage?.PromptTokens ?? 0,
                body.Usage?.CompletionTokens ?? 0,
                body.Usage?.CompletionTokensDetails?.ReasoningTokens));

        var verdict = MatchResponseParser.Parse(content, aliases, stamp);
        return (stamp, verdict);
    }

    private void LogAuthHint(int? httpStatus) =>
        logger.LogEvent(events, new TrynetEvent(TrynetEventCodes.AiDenied)
            { Source = "Foundry", Function = TrynetEventFunctions.Match, HttpStatus = httpStatus }, null,
            "Foundry nekade inloggningen eller anropet, HTTP-status {HttpStatus}. Kontrollera att PIM-rollen Azure AI " +
            "Developer är aktiverad och att 'az login' är gjord mot rätt tenant — se README.md i examensdemons rot.", httpStatus);

    private object BuildRequestBody(
        Assignment assignment, IReadOnlyList<MaskedCandidate> candidates, IReadOnlyList<string> aliases) => new
        {
            model = options.Deployment,
            messages = new object[]
            {
                new { role = "system", content = promptBuilder.BuildSystemPrompt() },
                new { role = "user", content = promptBuilder.BuildUserMessage(assignment.Title, assignment.Location, assignment.Description, candidates) },
            },
            response_format = promptBuilder.BuildResponseFormat(aliases),
            reasoning_effort = options.ReasoningEffort,
        };

    private sealed record FoundryChatCompletionResponse(
        [property: JsonPropertyName("model")] string? Model,
        [property: JsonPropertyName("choices")] List<FoundryChoice>? Choices,
        [property: JsonPropertyName("usage")] FoundryUsage? Usage);

    private sealed record FoundryChoice(
        [property: JsonPropertyName("message")] FoundryMessage? Message,
        [property: JsonPropertyName("finish_reason")] string? FinishReason);

    private sealed record FoundryMessage([property: JsonPropertyName("content")] string? Content);

    private sealed record FoundryUsage(
        [property: JsonPropertyName("prompt_tokens")] int PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int CompletionTokens,
        [property: JsonPropertyName("completion_tokens_details")] FoundryCompletionTokensDetails? CompletionTokensDetails);

    private sealed record FoundryCompletionTokensDetails(
        [property: JsonPropertyName("reasoning_tokens")] int? ReasoningTokens);
}
