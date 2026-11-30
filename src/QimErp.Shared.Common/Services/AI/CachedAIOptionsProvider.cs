using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using QFace.Sdk.AI.Models;
using QFace.Sdk.AI.Services;
using QimErp.Shared.Common.Constants;
using QimErp.Shared.Common.Middlewares;
using QimErp.Shared.Common.Services.Auth;
using QimErp.Shared.Common.Services.Cache;
using QimErp.Shared.Common.Services.MultiTenancy;

namespace QimErp.Shared.Common.Services.AI;

public sealed class CachedAIOptionsProvider(
    IOptions<AIOptions> localOptions,
    IServiceScopeFactory scopeFactory,
    ILogger<CachedAIOptionsProvider> logger) : IAIOptionsProvider
{
    private static readonly TimeSpan FreshWindow = TimeSpan.FromMinutes(5);
    private const string GlobalCacheKey = "__global__";

    // Keyed by tenant id (or GlobalCacheKey for the platform-wide fallback) — a single shared
    // slot would let one tenant's resolved options leak to another for up to FreshWindow.
    private readonly ConcurrentDictionary<string, (AIOptions Options, DateTimeOffset CachedAt)> _cache = new();

    public async Task<AIOptions> GetOptionsAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        if (!string.IsNullOrWhiteSpace(tenantId))
            return await GetTenantOptionsAsync(tenantId, cancellationToken);

        var local = localOptions.Value;
        if (HasAnyProviderKey(local))
        {
            return local;
        }

        return await GetGlobalOptionsAsync();
    }

    private string ResolveTenantId()
    {
        using var scope = scopeFactory.CreateScope();
        var actorTenant = TenantContextMiddleware.NormalizeTenantId(
            scope.ServiceProvider.GetService<ICurrentUserService>()?.GetTenantId());
        var ambientTenant = TenantContextMiddleware.NormalizeTenantId(
            scope.ServiceProvider.GetService<ITenantContext>()?.TenantId);
        if (string.IsNullOrWhiteSpace(actorTenant))
            return ambientTenant ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(ambientTenant) && !string.Equals(actorTenant, ambientTenant, StringComparison.Ordinal))
            throw new InvalidOperationException("Conflicting workspace context for AI drafting.");

        return actorTenant;
    }

    private async Task<AIOptions> GetTenantOptionsAsync(string tenantId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = scopeFactory.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<ISharedDistributedCacheService>();
        var policy = await cache.GetAsync<TenantAIEffectivePolicy>(SharedCacheKeys.TenantAIEffectivePolicy(tenantId));
        if (policy is null || !policy.Enabled)
            throw new InvalidOperationException("AI drafting is not enabled for this workspace.");

        var key = policy.UseTenantProvider switch
        {
            true => SharedCacheKeys.TenantAIProviderConfig(tenantId),
            false => SharedCacheKeys.OperatorAIProviderConfig(),
            null => throw new InvalidOperationException("The selected workspace AI provider is unavailable.")
        };
        var options = await cache.GetAsync<AIOptions>(key);
        if (options is null)
            throw new InvalidOperationException("The selected workspace AI provider is unavailable.");

        cancellationToken.ThrowIfCancellationRequested();
        return options.BindToTenantProvider();
    }

    private async Task<AIOptions> GetGlobalOptionsAsync()
    {
        if (_cache.TryGetValue(GlobalCacheKey, out var fresh) && DateTimeOffset.UtcNow - fresh.CachedAt < FreshWindow)
        {
            return fresh.Options;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var cache = scope.ServiceProvider.GetRequiredService<ISharedDistributedCacheService>();
            var entry = await cache.GetAsync<AIOptions>(SharedCacheKeys.PlatformAIProviderConfig());

            if (entry is not null)
            {
                _cache[GlobalCacheKey] = (entry, DateTimeOffset.UtcNow);
                return entry;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read platform AI provider config from cache");
        }

        if (_cache.TryGetValue(GlobalCacheKey, out var stale))
        {
            logger.LogWarning("Serving stale cached AI provider config — cache read failed or returned nothing");
            return stale.Options;
        }

        throw new InvalidOperationException(
            "No AI provider configuration available locally or from the shared cache. " +
            "Ensure IAM's PlatformAIConfigSeedService has run at least once.");
    }

    private static bool HasAnyProviderKey(AIOptions options) =>
        !string.IsNullOrEmpty(options.OpenAI.ApiKey)
        || !string.IsNullOrEmpty(options.Anthropic.ApiKey)
        || !string.IsNullOrEmpty(options.GoogleGemini.ApiKey)
        || !string.IsNullOrEmpty(options.DeepSeek.ApiKey);
}
