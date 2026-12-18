using Trynet.Api.Telemetry;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Identity;

using Trynet.Api.Ai;
using Trynet.Api.Events;

namespace Trynet.Api.Ai.CvImport;

public sealed class FoundryProfileAdditionsClient(
    HttpClient httpClient,
    TokenCredential credential,
    AiFoundryOptions options,
    ILogger<FoundryProfileAdditionsClient> logger,
    TrynetEventRecorder? events = null) : IProfileAdditionsClient
{
    private static readonly string[] Scopes = ["https://cognitiveservices.azure.com/.default"];

    public async Task<ProfileAdditionsResponse> SuggestAsync(string text, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        string token;
        try
        {
            token = (await credential.GetTokenAsync(new TokenRequestContext(Scopes), ct)).Token;
        }
        catch (Exception ex) when (ex is CredentialUnavailableException or AuthenticationFailedException)
        {
            throw new AiClientException("Kunde inte hämta ett Entra ID-token för Foundry.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "openai/v1/chat/completions")
        {
            Content = JsonContent.Create(new
            {
                model = options.Deployment,
                messages = new object[]
                {
                    new { role = "system", content = ProfileAdditionsPrompt.BuildSystemPrompt() },
                    new { role = "user", content = text },
                },
                response_format = ProfileAdditionsPrompt.BuildResponseFormat(),
                reasoning_effort = options.ReasoningEffort,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, ct);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new AiClientException("Foundry svarade inte inom tidsgränsen.");
        }

        using var responseLifetime = response;
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                await logger.LogEventAsync(events, new TrynetEvent(TrynetEventCodes.AiDenied)
                    { Source = "Foundry", Function = TrynetEventFunctions.ProfileAdditions, HttpStatus = (int)response.StatusCode }, null,
                    "Foundry nekade anropet för {Function}, HTTP-status {HttpStatus}. Kontrollera webbappens behörighet.",
                    TrynetEventFunctions.ProfileAdditions, (int)response.StatusCode);
            }
            throw new AiClientException($"Foundry svarade med HTTP {(int)response.StatusCode}.", (int)response.StatusCode);
        }

        Envelope? body;
        try
        {
            body = await response.Content.ReadFromJsonAsync<Envelope>(ct);
        }
        catch (System.Text.Json.JsonException)
        {
            throw new AiClientException("Foundry-svarets kuvert gick inte att tolka som JSON.");
        }

        var choice = body?.Choices?.FirstOrDefault()
            ?? throw new AiClientException("Foundry-svaret innehöll inget choices-element.");
        if (string.Equals(choice.FinishReason, "content_filter", StringComparison.Ordinal))
        {
            throw new AiClientException("Foundry avvisade svaret på grund av sitt innehållsfilter.");
        }
        if (body!.Model is null || !body.Model.Contains(options.ModelVersion!, StringComparison.Ordinal))
        {
            throw new AiClientException("Foundry svarade med en oväntad modellversion.");
        }

        if (choice.FinishReason != "stop") throw new AiClientException("AI:ns profilunderlagsvar var ofullständigt. Försök igen.");
        var content = choice.Message?.Content
            ?? throw new AiClientException("Foundry-svaret saknade innehåll i meddelandet.");
        var stamp = new AiResponseStamp(
            new ModelId(options.Deployment, options.ModelVersion!),
            ProfileAdditionsPrompt.Version,
            options.ReasoningEffort,
            new AiTokenUsage(body.Usage?.PromptTokens ?? 0, body.Usage?.CompletionTokens ?? 0));
        var extraction = ProfileAdditionsPrompt.Parse(content);

        logger.LogInformation(
            "Profilförslag med AI: modell {ModelId}, prompt {PromptVersion}, {InputTokens} token in, {OutputTokens} token ut, {ElapsedMilliseconds} ms.",
            stamp.ModelId, stamp.PromptVersion, stamp.Usage.InputTokens, stamp.Usage.OutputTokens, stopwatch.ElapsedMilliseconds);
        TrynetTelemetry.RecordAiTokens(stamp.PromptVersion, stamp.Usage.InputTokens, stamp.Usage.OutputTokens, stamp.Usage.ReasoningTokens);
        return extraction;
    }

    private sealed record Envelope(
        [property: JsonPropertyName("model")] string? Model,
        [property: JsonPropertyName("choices")] List<Choice>? Choices,
        [property: JsonPropertyName("usage")] Usage? Usage);

    private sealed record Choice(
        [property: JsonPropertyName("message")] Message? Message,
        [property: JsonPropertyName("finish_reason")] string? FinishReason);

    private sealed record Message([property: JsonPropertyName("content")] string? Content);

    private sealed record Usage(
        [property: JsonPropertyName("prompt_tokens")] int PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int CompletionTokens);
}
