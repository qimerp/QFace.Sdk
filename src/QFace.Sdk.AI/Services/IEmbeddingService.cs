namespace QFace.Sdk.AI.Services;

public interface IEmbeddingService
{
    Task<EmbeddingResponse> GenerateEmbeddingAsync(EmbeddingRequest request, CancellationToken cancellationToken = default);
}
