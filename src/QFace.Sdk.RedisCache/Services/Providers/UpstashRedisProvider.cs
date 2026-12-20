using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json.Linq;
using QFace.Sdk.RedisCache.Models;

namespace QFace.Sdk.RedisCache.Services.Providers;

public class UpstashRedisProvider : IRedisProvider, IRedisValueProbe
{
    private readonly UpstashOptions _options;
    private readonly HttpClient _httpClient;
    private readonly ILogger<UpstashRedisProvider> _logger;

    private const int ScanBatchSize = 500;
    private const int MaxScanPages = 100000;

    public UpstashRedisProvider(
        UpstashOptions options,
        IHttpClientFactory httpClientFactory,
        ILogger<UpstashRedisProvider> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        if (string.IsNullOrEmpty(options.Url))
            throw new ArgumentException("Upstash URL is required", nameof(options));
        if (string.IsNullOrEmpty(options.Token))
            throw new ArgumentException("Upstash Token is required", nameof(options));

        _httpClient = httpClientFactory.CreateClient("UpstashRedis");
        _httpClient.BaseAddress = new Uri(options.Url);
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.Token);
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<T> GetAsync<T>(string key)
    {
        var result = await ExecuteCommandAsync<string>("GET", new[] { key });
        if (string.IsNullOrEmpty(result))
            return default(T);

        return Deserialize<T>(key, result!);
    }

    async Task<(bool Found, T Value)> IRedisValueProbe.TryGetAsync<T>(string key)
    {
        var (outcome, value) = await ((IRedisValueProbe)this).ProbeAsync<T>(key);
        return outcome == RedisReadOutcome.Found ? (true, value) : (false, default!);
    }

    async Task<(RedisReadOutcome Outcome, T Value)> IRedisValueProbe.ProbeAsync<T>(string key)
    {
        var result = await ExecuteCommandAsync<string>("GET", new[] { key });
        if (result == null)
            return (RedisReadOutcome.Missing, default!);

        if (result.Length == 0)
            return (RedisReadOutcome.Found, default!);

        if (typeof(T) == typeof(string))
            return (RedisReadOutcome.Found, (T)(object)result);

        try
        {
            return (RedisReadOutcome.Found, JsonConvert.DeserializeObject<T>(result, RedisJsonSettings.Settings)!);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to deserialize cached value for key {Key} as {Type} ({ExceptionType})", key, typeof(T).Name, ex.GetType().Name);
            return (RedisReadOutcome.Unreadable, default!);
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null)
    {
        var serialized = Serialize(value);
        var args = new List<string> { key, serialized };

        if (expiration.HasValue)
        {
            args.Add("EX");
            args.Add(((int)expiration.Value.TotalSeconds).ToString());
        }

        await ExecuteCommandAsync<string>("SET", args.ToArray());
    }

    public async Task<bool> RemoveAsync(string key)
    {
        var result = await ExecuteCommandAsync<long>("DEL", new[] { key });
        return result > 0;
    }

    public async Task<bool> ExistsAsync(string key)
    {
        var result = await ExecuteCommandAsync<long>("EXISTS", new[] { key });
        return result > 0;
    }

    public async Task<Dictionary<string, T>> GetManyAsync<T>(params string[] keys)
    {
        if (keys == null || keys.Length == 0)
            return new Dictionary<string, T>();

        var result = await ExecuteCommandAsync<string[]>("MGET", keys);
        var dictionary = new Dictionary<string, T>();

        for (int i = 0; i < keys.Length; i++)
        {
            if (result != null && i < result.Length && !string.IsNullOrEmpty(result[i]))
            {
                dictionary[keys[i]] = Deserialize<T>(keys[i], result[i]);
            }
        }

        return dictionary;
    }

    public async Task SetManyAsync<T>(Dictionary<string, T> items, TimeSpan? expiration = null)
    {
        if (items == null || items.Count == 0)
            return;

        var tasks = items.Select(item => SetAsync(item.Key, item.Value, expiration));
        await Task.WhenAll(tasks);
    }

    public async Task RemoveManyAsync(params string[] keys)
    {
        if (keys == null || keys.Length == 0)
            return;

        await ExecuteCommandAsync<long>("DEL", keys);
    }

    public async Task<long> RemoveByPatternAsync(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return 0;

        var deleted = 0L;
        var cursor = "0";
        var pages = 0;

        do
        {
            if (++pages > MaxScanPages)
            {
                throw new InvalidOperationException("SCAN exceeded the maximum page count");
            }

            var page = await ExecuteCommandAsync<JArray>("SCAN", new[] { cursor, "MATCH", pattern, "COUNT", ScanBatchSize.ToString() });
            if (page == null || page.Count < 2)
            {
                throw new InvalidOperationException("Unexpected SCAN response");
            }

            cursor = page[0].ToString();
            var keys = page[1].Values<string>().Where(k => !string.IsNullOrEmpty(k)).ToArray();
            foreach (var chunk in keys.Chunk(ScanBatchSize))
            {
                deleted += await ExecuteCommandAsync<long>("DEL", chunk!);
            }
        }
        while (cursor != "0");

        return deleted;
    }

    public async Task<bool> SetIfNotExistsAsync<T>(string key, T value, TimeSpan? expiration = null)
    {
        var serialized = Serialize(value);
        var args = new List<string> { key, serialized };

        if (expiration.HasValue)
        {
            args.Add("EX");
            args.Add(((int)expiration.Value.TotalSeconds).ToString());
        }

        var result = await ExecuteCommandAsync<long>("SETNX", args.ToArray());
        return result > 0;
    }

    public async Task<TimeSpan?> GetTimeToLiveAsync(string key)
    {
        var result = await ExecuteCommandAsync<long>("TTL", new[] { key });
        if (result < 0)
            return null;

        return TimeSpan.FromSeconds(result);
    }

    public async Task<bool> ExtendExpirationAsync(string key, TimeSpan expiration)
    {
        var result = await ExecuteCommandAsync<long>("EXPIRE", new[] { key, ((int)expiration.TotalSeconds).ToString() });
        return result > 0;
    }

    public async Task<T> HashGetAsync<T>(string key, string field)
    {
        var result = await ExecuteCommandAsync<string>("HGET", new[] { key, field });
        if (string.IsNullOrEmpty(result))
            return default(T);

        return Deserialize<T>(key, result);
    }

    public async Task<bool> HashSetAsync<T>(string key, string field, T value)
    {
        var serialized = Serialize(value);
        var result = await ExecuteCommandAsync<long>("HSET", new[] { key, field, serialized });
        return result >= 0;
    }

    public async Task<Dictionary<string, T>> HashGetAllAsync<T>(string key)
    {
        var result = await ExecuteCommandAsync<string[]>("HGETALL", new[] { key });
        if (result == null || result.Length == 0)
            return new Dictionary<string, T>();

        var dictionary = new Dictionary<string, T>();
        for (int i = 0; i < result.Length; i += 2)
        {
            if (i + 1 < result.Length)
            {
                dictionary[result[i]] = Deserialize<T>(key, result[i + 1]);
            }
        }

        return dictionary;
    }

    public async Task<long> ListPushAsync<T>(string key, T value)
    {
        var serialized = Serialize(value);
        return await ExecuteCommandAsync<long>("LPUSH", new[] { key, serialized });
    }

    public async Task<T> ListPopAsync<T>(string key)
    {
        var result = await ExecuteCommandAsync<string>("LPOP", new[] { key });
        if (string.IsNullOrEmpty(result))
            return default(T);

        return Deserialize<T>(key, result);
    }

    public async Task<List<T>> ListGetRangeAsync<T>(string key, long start, long stop)
    {
        var result = await ExecuteCommandAsync<string[]>("LRANGE", new[] { key, start.ToString(), stop.ToString() });
        if (result == null || result.Length == 0)
            return new List<T>();

        return result.Select(item => Deserialize<T>(key, item)).ToList();
    }

    public async Task<bool> SetAddAsync<T>(string key, T value)
    {
        var serialized = Serialize(value);
        var result = await ExecuteCommandAsync<long>("SADD", new[] { key, serialized });
        return result > 0;
    }

    public async Task<bool> SetContainsAsync<T>(string key, T value)
    {
        var serialized = Serialize(value);
        var result = await ExecuteCommandAsync<long>("SISMEMBER", new[] { key, serialized });
        return result > 0;
    }

    public async Task<List<T>> SetGetAllAsync<T>(string key)
    {
        var result = await ExecuteCommandAsync<string[]>("SMEMBERS", new[] { key });
        if (result == null || result.Length == 0)
            return new List<T>();

        return result.Select(item => Deserialize<T>(key, item)).ToList();
    }

    private async Task<TResult> ExecuteCommandAsync<TResult>(string command, string[] args)
    {
        int attempt = 0;
        Exception lastException = null;

        while (attempt <= _options.RetryCount)
        {
            try
            {
                // Upstash REST API expects an array format: ["COMMAND", "arg1", "arg2", ...]
                var commandArray = new List<object> { command };
                if (args != null && args.Length > 0)
                {
                    commandArray.AddRange(args);
                }

                var json = JsonConvert.SerializeObject(commandArray);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                _logger.LogDebug("Upstash Redis request: {Command}", command);

                var response = await _httpClient.PostAsync("", content);

                var responseJson = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Upstash Redis API error: Status {StatusCode}, Command {Command}",
                        response.StatusCode, command);
                    throw new HttpRequestException($"Upstash Redis API returned {response.StatusCode}");
                }

                try
                {
                    var responseObj = JsonConvert.DeserializeObject<UpstashResponse<TResult>>(responseJson);

                    if (responseObj == null)
                    {
                        _logger.LogWarning("Upstash returned null response for command {Command}", command);
                        return default(TResult);
                    }

                    if (responseObj.error != null)
                    {
                        _logger.LogError("Upstash Redis API error for command {Command}", command);
                        throw new InvalidOperationException($"Upstash Redis API error for command '{command}'");
                    }

                    if (!EqualityComparer<TResult>.Default.Equals(responseObj.result!, default!))
                    {
                        if (typeof(TResult).IsValueType)
                        {
                            if (!EqualityComparer<TResult>.Default.Equals(responseObj.result, default(TResult)))
                            {
                                return responseObj.result;
                            }
                        }
                        else
                        {
                            return responseObj.result;
                        }
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogError("Failed to deserialize Upstash response for command {Command} ({ExceptionType})", command, ex.GetType().Name);
                    throw;
                }

                return default(TResult);
            }
            catch (Exception ex)
            {
                lastException = ex;
                attempt++;

                if (attempt <= _options.RetryCount)
                {
                    var delay = (int)(_options.RetryBaseDelayMs * Math.Pow(2, attempt - 1));
                    _logger.LogWarning(
                        "Upstash Redis command failed (attempt {Attempt}/{MaxRetries}): {Command} ({ExceptionType}). Retrying in {Delay}ms...",
                        attempt, _options.RetryCount + 1, command, ex.GetType().Name, delay);

                    await Task.Delay(delay);
                }
            }
        }

        _logger.LogError("Upstash Redis command failed after {Retries} attempts: {Command} ({ExceptionType})",
            _options.RetryCount + 1, command, lastException?.GetType().Name);
        throw new InvalidOperationException($"Failed to execute Redis command '{command}' after {_options.RetryCount + 1} attempts", lastException);
    }

    private static string? Serialize<T>(T value)
    {
        if (EqualityComparer<T>.Default.Equals(value, default!))
            return null;

        if (value is string str)
            return str;

        return JsonConvert.SerializeObject(value, RedisJsonSettings.Settings);
    }

    private T Deserialize<T>(string key, string value)
    {
        if (string.IsNullOrEmpty(value))
            return default(T);

        if (typeof(T) == typeof(string))
            return (T)(object)value;

        try
        {
            return JsonConvert.DeserializeObject<T>(value, RedisJsonSettings.Settings);
        }
        catch (Exception ex)
        {
            _logger.LogError("Failed to deserialize Redis value for key {Key} as {Type} ({ExceptionType})", key, typeof(T).Name, ex.GetType().Name);
            return default(T);
        }
    }

    private sealed class UpstashResponse<T>
    {
        public T? result { get; init; }
        public string? error { get; init; }
    }
}

