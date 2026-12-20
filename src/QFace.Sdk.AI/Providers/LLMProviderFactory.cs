namespace QFace.Sdk.AI.Providers;

public class LLMProviderFactory
{
    private readonly Dictionary<string, ILLMProvider> _providers;
    private readonly ILogger<LLMProviderFactory> _logger;
    private readonly string _defaultProvider;

    public LLMProviderFactory(
        IEnumerable<ILLMProvider> providers,
        IOptions<AIOptions> options,
        ILogger<LLMProviderFactory> logger)
    {
        _logger = logger;
        _defaultProvider = options.Value.DefaultLLMProvider;
        _providers = providers.ToDictionary(p => p.ProviderName, p => p);
        
        _logger.LogInformation("LLMProviderFactory initialized with {Count} providers. Default: {DefaultProvider}", 
            _providers.Count, _defaultProvider);
    }

    /// <summary>Null returns the default provider; throws ArgumentException for an unknown name.</summary>
    public ILLMProvider GetProvider(string? providerName = null)
    {
        var name = providerName ?? _defaultProvider;
        
        if (!_providers.TryGetValue(name, out var provider))
        {
            var availableProviders = string.Join(", ", _providers.Keys);
            throw new ArgumentException(
                $"LLM provider '{name}' not found. Available providers: {availableProviders}");
        }

        return provider;
    }

    public Dictionary<string, ILLMProvider> GetAllProviders()
    {
        return new Dictionary<string, ILLMProvider>(_providers);
    }

    public string GetDefaultProviderName()
    {
        return _defaultProvider;
    }
}

