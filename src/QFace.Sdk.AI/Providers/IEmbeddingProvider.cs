namespace QFace.Sdk.AI.Providers;

public interface IEmbeddingProvider
{
    string ProviderName { get; }

    Task<bool> InitializeAsync();

    Task<EmbeddingResponse> GenerateEmbeddingAsync(EmbeddingRequest request, CancellationToken cancellationToken = default);

    Task<bool> IsAvailableAsync();
}
