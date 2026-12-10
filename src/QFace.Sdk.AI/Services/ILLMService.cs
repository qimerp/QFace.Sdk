namespace QFace.Sdk.AI.Services;

public interface ILLMService
{
    Task<LLMResponse> GenerateCompletionAsync(LLMRequest request, CancellationToken cancellationToken = default);
    
    Task<LLMResponse> GenerateChatCompletionAsync(LLMRequest request, CancellationToken cancellationToken = default);
}

