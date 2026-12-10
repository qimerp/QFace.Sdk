namespace QFace.Sdk.AI.Services;

public interface IAIOptionsProvider
{
    Task<AIOptions> GetOptionsAsync(CancellationToken cancellationToken = default);
}
