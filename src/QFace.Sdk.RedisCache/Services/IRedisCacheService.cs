namespace QFace.Sdk.RedisCache.Services;

public interface IRedisCacheService
{
    Task<T> GetAsync<T>(string key);

    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null);

    Task<bool> RemoveAsync(string key);

    Task<bool> ExistsAsync(string key);

    Task<Dictionary<string, T>> GetManyAsync<T>(params string[] keys);

    Task SetManyAsync<T>(Dictionary<string, T> items, TimeSpan? expiration = null);

    Task RemoveManyAsync(params string[] keys);

    Task<long> RemoveByPatternAsync(string pattern);

    Task<bool> SetIfNotExistsAsync<T>(string key, T value, TimeSpan? expiration = null);

    Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null);

    Task<TimeSpan?> GetTimeToLiveAsync(string key);

    Task<bool> ExtendExpirationAsync(string key, TimeSpan expiration);

    Task<T> HashGetAsync<T>(string key, string field);

    Task<bool> HashSetAsync<T>(string key, string field, T value);

    Task<Dictionary<string, T>> HashGetAllAsync<T>(string key);

    Task<long> ListPushAsync<T>(string key, T value);

    Task<T> ListPopAsync<T>(string key);

    Task<List<T>> ListGetRangeAsync<T>(string key, long start, long stop);

    Task<bool> SetAddAsync<T>(string key, T value);

    Task<bool> SetContainsAsync<T>(string key, T value);

    Task<List<T>> SetGetAllAsync<T>(string key);
}

