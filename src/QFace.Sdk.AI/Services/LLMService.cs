namespace QFace.Sdk.AI.Services;

/// <summary>
/// Service for interacting with LLM providers
/// </summary>
public class LLMService : ILLMService
{
    private readonly LLMProviderFactory _providerFactory;
    private readonly IAIOptionsProvider _optionsProvider;
    private readonly ILogger<LLMService> _logger;

    /// <summary>
    /// Initializes a new instance of LLMService
    /// </summary>
    public LLMService(
        LLMProviderFactory providerFactory,
        IAIOptionsProvider optionsProvider,
        ILogger<LLMService> logger)
    {
        _providerFactory = providerFactory;
        _optionsProvider = optionsProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<LLMResponse> GenerateCompletionAsync(LLMRequest request, CancellationToken cancellationToken = default)
    {
        var options = await _optionsProvider.GetOptionsAsync(cancellationToken);
        var providerName = ResolveProvider(request, options);
        var provider = _providerFactory.GetProvider(providerName);

        _logger.LogInformation("Generating completion using {Provider} provider", providerName);

        return await provider.GenerateCompletionAsync(UseConfiguredModel(request, options), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<LLMResponse> GenerateChatCompletionAsync(LLMRequest request, CancellationToken cancellationToken = default)
    {
        var options = await _optionsProvider.GetOptionsAsync(cancellationToken);
        var providerName = ResolveProvider(request, options);
        var provider = _providerFactory.GetProvider(providerName);

        _logger.LogInformation("Generating chat completion using {Provider} provider", providerName);

        return await provider.GenerateChatCompletionAsync(UseConfiguredModel(request, options), cancellationToken);
    }
    private static string ResolveProvider(LLMRequest request, AIOptions options)
    {
        if (!options.TenantProviderBound)
            return request.Provider ?? options.DefaultLLMProvider;

        if (request.Provider is not null && !request.Provider.Equals(options.DefaultLLMProvider, StringComparison.OrdinalIgnoreCase)
            || request.Model is not null && !request.Model.Equals(options.TenantModel, StringComparison.Ordinal))
            throw new InvalidOperationException("The requested provider or model is not configured for this workspace.");

        return options.DefaultLLMProvider;
    }

    private static LLMRequest UseConfiguredModel(LLMRequest request, AIOptions options)
        => options.TenantProviderBound && request.Model is not null
            ? new LLMRequest
            {
                Prompt = request.Prompt,
                MaxTokens = request.MaxTokens,
                Temperature = request.Temperature,
                Parameters = request.Parameters,
                Messages = request.Messages
            }
            : request;

}

