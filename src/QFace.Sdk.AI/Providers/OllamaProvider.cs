using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QFace.Sdk.AI.Models;
using QFace.Sdk.AI.Services;

namespace QFace.Sdk.AI.Providers;

/// <summary>Calls the configured managed Ollama chat endpoint.</summary>
public sealed class OllamaProvider(IAIOptionsProvider optionsProvider, IConfiguration configuration) : ILLMProvider
{
    internal const string Name = "Ollama";

    private static readonly HttpClient Client = new(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(45),
        MaxResponseContentBufferSize = 256 * 1024
    };

    /// <inheritdoc />
    public string ProviderName => Name;

    /// <inheritdoc />
    public Task<bool> InitializeAsync() => IsAvailableAsync();

    /// <inheritdoc />
    public async Task<bool> IsAvailableAsync()
        => TryResolve(await optionsProvider.GetOptionsAsync(), out _);

    /// <inheritdoc />
    public Task<LLMResponse> GenerateCompletionAsync(LLMRequest request, CancellationToken cancellationToken = default)
        => GenerateChatCompletionAsync(request, cancellationToken);

    /// <inheritdoc />
    public async Task<LLMResponse> GenerateChatCompletionAsync(
        LLMRequest request, CancellationToken cancellationToken = default)
    {
        var options = await optionsProvider.GetOptionsAsync(cancellationToken);
        if (!TryResolve(options, out var endpoint))
            throw new InvalidOperationException("Managed Ollama is unavailable.");

        var config = options.OpenAI;
        if (request.Model is not null && !string.Equals(request.Model, config.DefaultModel, StringComparison.Ordinal))
            throw new InvalidOperationException("The requested model is not configured for managed Ollama.");

        var messages = request.Messages?.Select(message => new
        {
            role = message.Role.ToLowerInvariant() switch
            {
                "system" => "system",
                "assistant" => "assistant",
                _ => "user"
            },
            content = message.Content
        }).ToList() ?? [];
        if (!string.IsNullOrWhiteSpace(request.Prompt))
            messages.Add(new { role = "user", content = request.Prompt });
        if (messages.Count == 0)
            throw new ArgumentException("Either Prompt or Messages must be provided.", nameof(request));

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey);
        httpRequest.Content = JsonContent.Create(new
        {
            model = config.DefaultModel,
            messages,
            max_tokens = Math.Clamp(request.MaxTokens ?? config.MaxTokens, 1, config.MaxTokens),
            stream = false
        });
        using var response = await Client.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("The configured Ollama provider did not complete the request.");

        using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken);
        if (document is null
            || !document.RootElement.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0
            || !choices[0].TryGetProperty("message", out var message)
            || !message.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException("The configured Ollama provider returned an invalid response.");

        return new LLMResponse { Content = content.GetString()!, Provider = Name, Model = config.DefaultModel };
    }

    private bool TryResolve(AIOptions options, out Uri? endpoint)
    {
        endpoint = null;
        var config = options.OpenAI;
        if (!string.Equals(options.DefaultLLMProvider, Name, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(config.ApiKey)
            || string.IsNullOrWhiteSpace(config.DefaultModel)
            || config.MaxTokens <= 0
            || !Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out var origin)
            || origin.Scheme != Uri.UriSchemeHttps || !origin.IsDefaultPort
            || origin.HostNameType != UriHostNameType.Dns || origin.IsLoopback
            || origin.UserInfo.Length != 0 || origin.Query.Length != 0 || origin.Fragment.Length != 0
            || origin.AbsolutePath is not ("/v1" or "/v1/")
            || !configuration.GetSection("ManagedOllama:AllowedHosts").GetChildren()
                .Any(host => string.Equals(host.Value?.Trim(), origin.IdnHost, StringComparison.OrdinalIgnoreCase)))
            return false;

        endpoint = new Uri(origin, "/v1/chat/completions");
        return true;
    }
}
