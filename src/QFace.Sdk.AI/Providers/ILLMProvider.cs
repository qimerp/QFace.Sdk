namespace QFace.Sdk.AI.Providers;

public interface ILLMProvider
{
    string ProviderName { get; }
    
    Task<bool> InitializeAsync();
    
    Task<Models.LLMResponse> GenerateCompletionAsync(Models.LLMRequest request, CancellationToken cancellationToken = default);
    
    Task<Models.LLMResponse> GenerateChatCompletionAsync(Models.LLMRequest request, CancellationToken cancellationToken = default);
    
    Task<bool> IsAvailableAsync();
}

