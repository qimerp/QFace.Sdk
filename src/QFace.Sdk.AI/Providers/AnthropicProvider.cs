using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using QFace.Sdk.AI.Models;
using QFace.Sdk.AI.Services;

namespace QFace.Sdk.AI.Providers;

/// <summary>Anthropic Messages API provider (Claude).</summary>
public class AnthropicProvider : ILLMProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IAIOptionsProvider _optionsProvider;
    private readonly ILogger<AnthropicProvider> _logger;
    private readonly HttpClient _httpClient;

    public string ProviderName => "Anthropic";

    public AnthropicProvider(
        IAIOptionsProvider optionsProvider,
        ILogger<AnthropicProvider> logger,
        HttpClient httpClient)
    {
        _optionsProvider = optionsProvider;
        _logger = logger;
        _httpClient = httpClient;
    }

    public async Task<bool> InitializeAsync()
    {
        var options = (await _optionsProvider.GetOptionsAsync()).Anthropic;
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            _logger.LogWarning("Anthropic API key is not configured");
            return false;
        }

        return true;
    }

    public Task<LLMResponse> GenerateCompletionAsync(LLMRequest request, CancellationToken cancellationToken = default)
        => GenerateChatCompletionAsync(request, cancellationToken);

    public async Task<LLMResponse> GenerateChatCompletionAsync(LLMRequest request, CancellationToken cancellationToken = default)
    {
        var providerOptions = (await _optionsProvider.GetOptionsAsync(cancellationToken)).Anthropic;
        if (string.IsNullOrWhiteSpace(providerOptions.ApiKey))
        {
            throw new InvalidOperationException("Anthropic provider is not initialized");
        }

        var (systemPrompt, messages) = BuildMessages(request);
        var model = string.IsNullOrWhiteSpace(request.Model) ? providerOptions.DefaultModel : request.Model;
        var maxTokens = request.MaxTokens is > 0 ? request.MaxTokens.Value : providerOptions.MaxTokens;
        var temperature = Math.Clamp(request.Temperature ?? providerOptions.Temperature, 0.0, 1.0);
        var baseUrl = (string.IsNullOrWhiteSpace(providerOptions.BaseUrl)
            ? "https://api.anthropic.com/v1"
            : providerOptions.BaseUrl).TrimEnd('/');
        var apiVersion = string.IsNullOrWhiteSpace(providerOptions.ApiVersion)
            ? "2023-06-01"
            : providerOptions.ApiVersion;

        var payload = new AnthropicRequest
        {
            Model = model,
            MaxTokens = maxTokens,
            Temperature = temperature,
            System = string.IsNullOrWhiteSpace(systemPrompt) ? null : systemPrompt,
            Messages = messages
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var url = $"{baseUrl}/messages";

        try
        {
            using var response = await SendWithRetryAsync(url, json, providerOptions.ApiKey, apiVersion, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var statusCode = (int)response.StatusCode;
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError(
                    "Anthropic API returned {StatusCode}: {Body}",
                    statusCode,
                    errorBody.Length > 500 ? errorBody[..500] : errorBody);
                throw new InvalidOperationException(
                    $"AI generation is currently unavailable (Anthropic API returned {statusCode}). " +
                    "Contact your administrator to check the configured API key.");
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var parsed = JsonSerializer.Deserialize<AnthropicResponse>(body, JsonOptions);
            if (parsed is null)
            {
                throw new InvalidOperationException("Empty response returned from Anthropic API");
            }

            var content = string.Concat(
                (parsed.Content ?? [])
                    .Where(block => string.Equals(block.Type, "text", StringComparison.OrdinalIgnoreCase) && block.Text is not null)
                    .Select(block => block.Text));

            var tokensUsed = (parsed.Usage?.InputTokens ?? 0) + (parsed.Usage?.OutputTokens ?? 0);

            return new LLMResponse
            {
                Content = content,
                Provider = ProviderName,
                Model = parsed.Model ?? model,
                TokensUsed = tokensUsed,
                Metadata = new Dictionary<string, object>
                {
                    ["FinishReason"] = parsed.StopReason ?? "end_turn",
                    ["InputTokens"] = parsed.Usage?.InputTokens ?? 0,
                    ["OutputTokens"] = parsed.Usage?.OutputTokens ?? 0
                }
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Error calling Anthropic API");
            throw new InvalidOperationException(
                $"AI generation is currently unavailable (Anthropic API returned {(int?)ex.StatusCode ?? 0}). " +
                "Contact your administrator to check the configured API key.", ex);
        }
    }

    public async Task<bool> IsAvailableAsync()
    {
        var options = (await _optionsProvider.GetOptionsAsync()).Anthropic;
        return !string.IsNullOrWhiteSpace(options.ApiKey);
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(
        string url,
        string json,
        string apiKey,
        string apiVersion,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            httpRequest.Headers.Add("x-api-key", apiKey);
            httpRequest.Headers.Add("anthropic-version", apiVersion);

            var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var status = (int)response.StatusCode;
            if ((status == (int)HttpStatusCode.TooManyRequests || status == 529) && attempt < 3)
            {
                response.Dispose();
                var delayMs = attempt * 4000;
                _logger.LogWarning(
                    "Anthropic transient status {StatusCode} on attempt {Attempt}/3, retrying in {DelayMs}ms",
                    status,
                    attempt,
                    delayMs);
                await Task.Delay(delayMs, cancellationToken);
                continue;
            }

            return response;
        }

        throw new InvalidOperationException("Anthropic API request exhausted retries.");
    }

    private static (string? System, List<AnthropicMessage> Messages) BuildMessages(LLMRequest request)
    {
        var systemParts = new List<string>();
        var rawTurns = new List<(string Role, string Content)>();

        if (request.Messages is { Count: > 0 })
        {
            foreach (var message in request.Messages)
            {
                if (string.IsNullOrWhiteSpace(message.Content)) continue;
                var role = message.Role.Trim().ToLowerInvariant();
                if (role == "system")
                {
                    systemParts.Add(message.Content);
                }
                else
                {
                    rawTurns.Add((role == "assistant" ? "assistant" : "user", message.Content));
                }
            }

            if (!string.IsNullOrWhiteSpace(request.Prompt))
            {
                rawTurns.Add(("user", request.Prompt));
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.Prompt))
        {
            rawTurns.Add(("user", request.Prompt));
        }

        if (rawTurns.Count == 0)
        {
            throw new ArgumentException("Either Prompt or Messages must be provided");
        }

        // Anthropic Messages API requires alternating roles starting with "user".
        var merged = new List<AnthropicMessage>();
        foreach (var (role, content) in rawTurns)
        {
            if (merged.Count == 0 && role != "user")
            {
                merged.Add(new AnthropicMessage { Role = "user", Content = content });
                continue;
            }

            if (merged.Count > 0 && merged[^1].Role == role)
            {
                merged[^1].Content = $"{merged[^1].Content}\n\n{content}";
            }
            else
            {
                merged.Add(new AnthropicMessage { Role = role, Content = content });
            }
        }

        var system = systemParts.Count > 0 ? string.Join("\n\n", systemParts) : null;
        return (system, merged);
    }

    private sealed class AnthropicRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("max_tokens")]
        public int MaxTokens { get; set; }

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("system")]
        public string? System { get; set; }

        [JsonPropertyName("messages")]
        public List<AnthropicMessage> Messages { get; set; } = [];
    }

    private sealed class AnthropicMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    private sealed class AnthropicResponse
    {
        [JsonPropertyName("model")]
        public string? Model { get; set; }

        [JsonPropertyName("stop_reason")]
        public string? StopReason { get; set; }

        [JsonPropertyName("content")]
        public List<AnthropicContentBlock>? Content { get; set; }

        [JsonPropertyName("usage")]
        public AnthropicUsage? Usage { get; set; }
    }

    private sealed class AnthropicContentBlock
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }

    private sealed class AnthropicUsage
    {
        [JsonPropertyName("input_tokens")]
        public int InputTokens { get; set; }

        [JsonPropertyName("output_tokens")]
        public int OutputTokens { get; set; }
    }
}
