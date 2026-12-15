namespace QFace.Sdk.RedisCache.Services.Providers;

public enum RedisReadOutcome
{
    Missing = 0,
    Found = 1,
    Unreadable = 2,
}

public interface IRedisValueProbe
{
    Task<(bool Found, T Value)> TryGetAsync<T>(string key);

    async Task<(RedisReadOutcome Outcome, T Value)> ProbeAsync<T>(string key)
    {
        var (found, value) = await TryGetAsync<T>(key);
        return found ? (RedisReadOutcome.Found, value) : (RedisReadOutcome.Missing, default!);
    }
}
