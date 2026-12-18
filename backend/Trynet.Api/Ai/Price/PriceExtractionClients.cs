using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Identity;
using Trynet.Api.Events;

namespace Trynet.Api.Ai.Price;

public sealed record PriceExtractionResult(PriceExtraction Extraction, AiTokenUsage Usage);

public interface IPriceExtractionClient
{

    bool IsAvailable { get; }

    Task<PriceExtractionResult> ExtractAsync(string title, string maskedText, CancellationToken ct);
}

public sealed class UnavailablePriceExtractionClient : IPriceExtractionClient
{
    public bool IsAvailable => false;

    public Task<PriceExtractionResult> ExtractAsync(string title, string maskedText, CancellationToken ct) =>
        throw new AiClientException("Prisläsningen kräver Foundry.");
}

public sealed class FoundryPriceExtractionClient(
    HttpClient httpClient,
    TokenCredential credential,
    AiFoundryOptions options,
    ILogger<FoundryPriceExtractionClient> logger,
    TrynetEventRecorder? events = null) : IPriceExtractionClient
{
    private static readonly string[] Scopes = ["https://cognitiveservices.azure.com/.default"];

    public bool IsAvailable => true;

    public async Task<PriceExtractionResult> ExtractAsync(string title, string maskedText, CancellationToken ct)
    {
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
                    new { role = "system", content = PriceExtractPrompt.BuildSystemPrompt() },
                    new { role = "user", content = PriceExtractPrompt.BuildUserMessage(title, maskedText) },
                },
                response_format = PriceExtractPrompt.BuildResponseFormat(),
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
                    { Source = "Foundry", Function = TrynetEventFunctions.Price, HttpStatus = (int)response.StatusCode }, null,
                    "Foundry nekade anropet för {Function}, HTTP-status {HttpStatus}. Kontrollera webbappens behörighet.",
                    TrynetEventFunctions.Price, (int)response.StatusCode);
            }
            throw new AiClientException($"Foundry svarade med HTTP {(int)response.StatusCode}.", (int)response.StatusCode);
        }

        Envelope? body;
        try
        {
            body = await response.Content.ReadFromJsonAsync<Envelope>(ct);
        }
        catch (JsonException)
        {
            throw new AiClientException("Foundry-svarets kuvert gick inte att tolka som JSON.");
        }

        var choice = body?.Choices?.FirstOrDefault()
            ?? throw new AiClientException("Foundry-svaret innehöll inget choices-element.");
        if (string.Equals(choice.FinishReason, "content_filter", StringComparison.Ordinal))
        {
            throw new JsonException("Foundry avvisade svaret på grund av sitt innehållsfilter.");
        }
        if (body!.Model is null || !body.Model.Contains(options.ModelVersion!, StringComparison.Ordinal))
        {
            throw new AiClientException("Foundry svarade med en oväntad modellversion.");
        }
        if (choice.FinishReason != "stop")
        {
            throw new JsonException("Prissvaret var ofullständigt.");
        }

        var content = choice.Message?.Content ?? throw new JsonException("Prissvaret saknade innehåll.");
        return new PriceExtractionResult(
            PriceExtractPrompt.Parse(content),
            new AiTokenUsage(body.Usage?.PromptTokens ?? 0, body.Usage?.CompletionTokens ?? 0));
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
