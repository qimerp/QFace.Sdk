namespace QFace.Sdk.AI.Services;

public class LocalAIOptionsProvider : IAIOptionsProvider
{
    private readonly AIOptions _options;

    public LocalAIOptionsProvider(IOptions<AIOptions> options)
    {
        _options = options.Value;
    }

    public Task<AIOptions> GetOptionsAsync(CancellationToken cancellationToken = default) => Task.FromResult(_options);
}
