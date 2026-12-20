using QFace.Sdk.RedisCache.Services;
using QFace.Sdk.RedisCache.Services.Providers;

namespace QimErp.Shared.Common.Services.Cache;

public class RedisCacheService(
    IRedisCacheService redisCacheService,
    ILogger<RedisCacheService> logger,
    IConfiguration configuration)
    : IDistributedCacheService, ICacheEntryReader
{
    private readonly bool _cacheEnabled = GetCacheEnabled(configuration);

    private static bool GetCacheEnabled(IConfiguration configuration)
    {
        var enabled = configuration.GetValue("RedisCache:Enabled", true);
        return enabled;
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        return await GetAsync<T>(key, null);
    }

    public async Task<T?> GetAsync<T>(string key, string? region = null)
    {
        if (!_cacheEnabled)
        {
            logger.LogDebug("Cache disabled - skipping GetAsync for key: {Key}", key);
            return default;
        }

        try
        {
            var fullKey = GetFullKey(key, region);
            if (redisCacheService is IRedisValueProbe probe)
            {
                var (found, value) = await probe.TryGetAsync<T>(fullKey);
                if (!found)
                {
                    logger.LogDebug("Cache miss for key: {Key}", fullKey);
                    return default;
                }

                logger.LogDebug("Cache hit for key: {Key}", fullKey);
                return value;
            }

            var cachedValue = await redisCacheService.GetAsync<T>(fullKey);

            if (EqualityComparer<T>.Default.Equals(cachedValue, default(T)))
            {
                var exists = await redisCacheService.ExistsAsync(fullKey);
                if (!exists)
                {
                    logger.LogDebug("Cache miss for key: {Key}", fullKey);
                    return default;
                }
            }

            logger.LogDebug("Cache hit for key: {Key}", fullKey);
            return cachedValue;
        }
        catch (Exception ex)
        {
            logger.LogError("Error retrieving from cache for key: {Key} as {Type} ({ExceptionType})", key, typeof(T).Name, ex.GetType().Name);
            return default;
        }
    }

    /// <summary>With <c>RedisCache:Enabled=false</c> every key is a Miss, so approval gating refuses workflow-enabled saves.</summary>
    public async Task<CacheReadResult<T>> ReadEntryAsync<T>(string key, string? region = null)
    {
        if (!_cacheEnabled)
        {
            logger.LogDebug("Cache disabled - ReadEntryAsync reporting a miss for key: {Key}", key);
            return CacheReadResult<T>.Missing();
        }

        try
        {
            var fullKey = GetFullKey(key, region);
            if (redisCacheService is IRedisValueProbe probe)
            {
                var (outcome, value) = await probe.ProbeAsync<T>(fullKey);
                if (outcome == RedisReadOutcome.Missing)
                    return CacheReadResult<T>.Missing();

                if (outcome == RedisReadOutcome.Found && value is not null)
                    return CacheReadResult<T>.Found(value);

                logger.LogWarning("Cache entry for key: {Key} exists but could not be read as {Type}", fullKey, typeof(T).Name);
                return CacheReadResult<T>.Unreadable();
            }

            var cachedValue = await redisCacheService.GetAsync<T>(fullKey);
            if (!EqualityComparer<T>.Default.Equals(cachedValue, default(T)))
                return CacheReadResult<T>.Found(cachedValue);

            if (!await redisCacheService.ExistsAsync(fullKey))
                return CacheReadResult<T>.Missing();

            if (cachedValue is not null)
                return CacheReadResult<T>.Found(cachedValue);

            logger.LogWarning("Cache entry for key: {Key} exists but could not be read as {Type}", fullKey, typeof(T).Name);
            return CacheReadResult<T>.Unreadable();
        }
        catch (Exception ex)
        {
            logger.LogError("Error retrieving from cache for key: {Key} as {Type} ({ExceptionType})", key, typeof(T).Name, ex.GetType().Name);
            return CacheReadResult<T>.Unreadable();
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null)
    {
        await SetAsync(key, value, expiration, null);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, string? region = null)
    {
        if (!_cacheEnabled)
        {
            logger.LogDebug("Cache disabled - skipping SetAsync for key: {Key}", key);
            return;
        }

        try
        {
            var fullKey = GetFullKey(key, region);
            var ttl = expiration ?? TimeSpan.FromMinutes(15);

            await redisCacheService.SetAsync(fullKey, value, ttl);
            logger.LogDebug("Cached value for key: {Key} with TTL: {Ttl}", fullKey, ttl);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error setting cache for key: {Key}", key);
        }
    }

    public async Task RemoveAsync(string key)
    {
        await RemoveAsync(key, null);
    }

    public async Task RemoveAsync(string key, string? region = null)
    {
        if (!_cacheEnabled)
        {
            logger.LogDebug("Cache disabled - skipping RemoveAsync for key: {Key}", key);
            return;
        }

        try
        {
            var fullKey = GetFullKey(key, region);
            await redisCacheService.RemoveAsync(fullKey);
            logger.LogDebug("Removed cache for key: {Key}", fullKey);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error removing cache for key: {Key}", key);
        }
    }

    public async Task RemoveByPatternAsync(string pattern)
    {
        await RemoveByPatternAsync(pattern, null);
    }

    public async Task RemoveByPatternAsync(string pattern, string? region = null)
    {
        if (!_cacheEnabled)
        {
            logger.LogDebug("Cache disabled - skipping RemoveByPatternAsync for pattern: {Pattern}", pattern);
            return;
        }

        try
        {
            var fullPattern = GetFullKey(pattern, region);
            var removedCount = await RemoveByPatternWithFallbackAsync(fullPattern);
            logger.LogDebug("Removed {RemovedCount} cache entries for pattern: {Pattern}", removedCount, fullPattern);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error removing cache by pattern: {Pattern}", pattern);
        }
    }

    public async Task<bool> ExistsAsync(string key)
    {
        return await ExistsAsync(key, null);
    }

    public async Task<bool> ExistsAsync(string key, string? region = null)
    {
        if (!_cacheEnabled)
        {
            logger.LogDebug("Cache disabled - ExistsAsync returning false for key: {Key}", key);
            return false;
        }

        try
        {
            var fullKey = GetFullKey(key, region);
            return await redisCacheService.ExistsAsync(fullKey);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking cache existence for key: {Key}", key);
            return false;
        }
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null)
    {
        return await GetOrSetAsync(key, factory, expiration, null);
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null, string? region = null)
    {
        if (!_cacheEnabled)
        {
            logger.LogDebug("Cache disabled - GetOrSetAsync calling factory directly for key: {Key}", key);
            return await factory();
        }

        var loaded = false;
        var faulted = false;
        T? value = default;

        async Task<T> TrackedFactory()
        {
            try
            {
                var result = await factory();
                value = result;
                loaded = true;
                return result;
            }
            catch
            {
                faulted = true;
                throw;
            }
        }

        try
        {
            var fullKey = GetFullKey(key, region);
            var ttl = expiration ?? TimeSpan.FromMinutes(15);
            return await redisCacheService.GetOrSetAsync(fullKey, TrackedFactory, ttl);
        }
        catch (Exception ex) when (!faulted)
        {
            logger.LogError("Error in GetOrSetAsync for key: {Key} as {Type} ({ExceptionType}), calling factory directly", key, typeof(T).Name, ex.GetType().Name);
            return loaded ? value! : await factory();
        }
    }

    private static string GetFullKey(string key, string? region)
    {
        return string.IsNullOrEmpty(region) ? key : $"{region}:{key}";
    }

    private async Task<long> RemoveByPatternWithFallbackAsync(string fullPattern)
    {
        // Reflection: older QFace.Sdk.RedisCache contracts lack RemoveByPatternAsync on the interface.
        var method = redisCacheService.GetType().GetMethod("RemoveByPatternAsync", new[] { typeof(string) });

        if (method == null)
        {
            logger.LogWarning(
                "IRedisCacheService implementation {ServiceType} does not support RemoveByPatternAsync. Pattern purge skipped for {Pattern}.",
                redisCacheService.GetType().FullName,
                fullPattern);
            return 0;
        }

        var result = method.Invoke(redisCacheService, [fullPattern]);
        if (result is not Task task)
        {
            logger.LogWarning(
                "RemoveByPatternAsync on {ServiceType} did not return Task. Pattern purge skipped for {Pattern}.",
                redisCacheService.GetType().FullName,
                fullPattern);
            return 0;
        }

        await task.ConfigureAwait(false);

        var resultProperty = task.GetType().GetProperty("Result");
        var value = resultProperty?.GetValue(task);
        if (value is long longValue)
        {
            return longValue;
        }

        if (value is int intValue)
        {
            return intValue;
        }

        return 0;
    }
}
