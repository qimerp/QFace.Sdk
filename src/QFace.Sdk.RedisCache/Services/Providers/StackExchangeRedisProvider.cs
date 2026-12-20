using StackExchange.Redis;
using QFace.Sdk.RedisCache.Models;

namespace QFace.Sdk.RedisCache.Services.Providers;

public class StackExchangeRedisProvider : IRedisProvider, IRedisValueProbe
{
    private readonly StackExchangeOptions _options;
    private readonly IConnectionMultiplexer _connection;
    private readonly IDatabase _database;
    private readonly ILogger<StackExchangeRedisProvider> _logger;

    private const int RemoveBatchSize = 500;

    public StackExchangeRedisProvider(
        StackExchangeOptions options,
        ILogger<StackExchangeRedisProvider> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        if (string.IsNullOrEmpty(options.ConnectionString))
            throw new ArgumentException("ConnectionString is required", nameof(options));

        var configurationOptions = ConfigurationOptions.Parse(options.ConnectionString);
        configurationOptions.ConnectTimeout = options.ConnectTimeout;
        configurationOptions.SyncTimeout = options.SyncTimeout;
        configurationOptions.AbortOnConnectFail = options.AbortOnConnectFail;

        _connection = ConnectionMultiplexer.Connect(configurationOptions);
        _database = _connection.GetDatabase(options.Database);

        _logger.LogInformation("StackExchange.Redis connected to {Endpoints}, Database: {Database}",
            DescribeEndpoints(configurationOptions), options.Database);
    }

    internal StackExchangeRedisProvider(
        StackExchangeOptions options,
        IConnectionMultiplexer connection,
        IDatabase database,
        ILogger<StackExchangeRedisProvider> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    internal static string DescribeEndpoints(ConfigurationOptions configurationOptions) =>
        string.Join(",", configurationOptions.EndPoints.Select(e => e switch
        {
            System.Net.DnsEndPoint dns => $"{dns.Host}:{dns.Port}",
            _ => e.ToString()
        }));

    public async Task<T> GetAsync<T>(string key)
    {
        var value = await _database.StringGetAsync(key);
        if (!value.HasValue)
            return default(T);

        return Deserialize<T>(key, value);
    }

    async Task<(bool Found, T Value)> IRedisValueProbe.TryGetAsync<T>(string key)
    {
        var (outcome, value) = await ((IRedisValueProbe)this).ProbeAsync<T>(key);
        return outcome == RedisReadOutcome.Found ? (true, value) : (false, default!);
    }

    async Task<(RedisReadOutcome Outcome, T Value)> IRedisValueProbe.ProbeAsync<T>(string key)
    {
        var value = await _database.StringGetAsync(key);
        if (!value.HasValue)
            return (RedisReadOutcome.Missing, default!);

        if (value.IsNullOrEmpty)
            return (RedisReadOutcome.Found, default!);

        var stringValue = value.ToString();
        if (typeof(T) == typeof(string))
            return (RedisReadOutcome.Found, (T)(object)stringValue);

        try
        {
            return (RedisReadOutcome.Found, JsonConvert.DeserializeObject<T>(stringValue, RedisJsonSettings.Settings)!);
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
        await _database.StringSetAsync(key, serialized, expiration);
    }

    public async Task<bool> RemoveAsync(string key)
    {
        return await _database.KeyDeleteAsync(key);
    }

    public async Task<bool> ExistsAsync(string key)
    {
        return await _database.KeyExistsAsync(key);
    }

    public async Task<Dictionary<string, T>> GetManyAsync<T>(params string[] keys)
    {
        if (keys == null || keys.Length == 0)
            return new Dictionary<string, T>();

        var redisKeys = keys.Select(k => (RedisKey)k).ToArray();
        var values = await _database.StringGetAsync(redisKeys);

        var dictionary = new Dictionary<string, T>();
        for (int i = 0; i < keys.Length; i++)
        {
            if (values[i].HasValue)
            {
                dictionary[keys[i]] = Deserialize<T>(keys[i], values[i]);
            }
        }

        return dictionary;
    }

    public async Task SetManyAsync<T>(Dictionary<string, T> items, TimeSpan? expiration = null)
    {
        if (items == null || items.Count == 0)
            return;

        if (expiration.HasValue)
        {
            // Pipeline individual SET ... PX commands so each key receives its TTL atomically.
            var batch = _database.CreateBatch();
            var tasks = new Task[items.Count];
            var i = 0;
            foreach (var kvp in items)
            {
                tasks[i++] = batch.StringSetAsync(kvp.Key, Serialize(kvp.Value), expiration.Value);
            }

            batch.Execute();
            await Task.WhenAll(tasks);
            return;
        }

        var keyValuePairs = items.Select(kvp =>
            new KeyValuePair<RedisKey, RedisValue>(kvp.Key, Serialize(kvp.Value))).ToArray();

        await _database.StringSetAsync(keyValuePairs);
    }

    public async Task RemoveManyAsync(params string[] keys)
    {
        if (keys == null || keys.Length == 0)
            return;

        var redisKeys = keys.Select(k => (RedisKey)k).ToArray();
        await _database.KeyDeleteAsync(redisKeys);
    }

    public async Task<long> RemoveByPatternAsync(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return 0;

        var deletedCount = 0L;
        var endpoints = _connection.GetEndPoints();

        foreach (var endpoint in endpoints)
        {
            IServer server;

            try
            {
                server = _connection.GetServer(endpoint);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to get Redis server for endpoint {Endpoint}", endpoint);
                continue;
            }

            if (!server.IsConnected)
            {
                continue;
            }

            var batch = new List<RedisKey>(RemoveBatchSize);

            await foreach (var key in server.KeysAsync(_options.Database, pattern: pattern, pageSize: RemoveBatchSize))
            {
                batch.Add(key);
                if (batch.Count >= RemoveBatchSize)
                {
                    deletedCount += await _database.KeyDeleteAsync(batch.ToArray());
                    batch.Clear();
                }
            }

            if (batch.Count > 0)
            {
                deletedCount += await _database.KeyDeleteAsync(batch.ToArray());
            }
        }

        _logger.LogDebug("Removed {DeletedCount} Redis keys matching pattern {Pattern}", deletedCount, pattern);
        return deletedCount;
    }

    public async Task<bool> SetIfNotExistsAsync<T>(string key, T value, TimeSpan? expiration = null)
    {
        var serialized = Serialize(value);
        return await _database.StringSetAsync(key, serialized, expiration, When.NotExists);
    }

    public async Task<TimeSpan?> GetTimeToLiveAsync(string key)
    {
        return await _database.KeyTimeToLiveAsync(key);
    }

    public async Task<bool> ExtendExpirationAsync(string key, TimeSpan expiration)
    {
        return await _database.KeyExpireAsync(key, expiration);
    }

    public async Task<T> HashGetAsync<T>(string key, string field)
    {
        var value = await _database.HashGetAsync(key, field);
        if (!value.HasValue)
            return default(T);

        return Deserialize<T>(key, value);
    }

    public async Task<bool> HashSetAsync<T>(string key, string field, T value)
    {
        var serialized = Serialize(value);
        return await _database.HashSetAsync(key, field, serialized);
    }

    public async Task<Dictionary<string, T>> HashGetAllAsync<T>(string key)
    {
        var hash = await _database.HashGetAllAsync(key);
        if (hash == null || hash.Length == 0)
            return new Dictionary<string, T>();

        return hash.ToDictionary(
            entry => entry.Name.ToString(),
            entry => Deserialize<T>(key, entry.Value)
        );
    }

    public async Task<long> ListPushAsync<T>(string key, T value)
    {
        var serialized = Serialize(value);
        return await _database.ListLeftPushAsync(key, serialized);
    }

    public async Task<T> ListPopAsync<T>(string key)
    {
        var value = await _database.ListLeftPopAsync(key);
        if (!value.HasValue)
            return default(T);

        return Deserialize<T>(key, value);
    }

    public async Task<List<T>> ListGetRangeAsync<T>(string key, long start, long stop)
    {
        var values = await _database.ListRangeAsync(key, start, stop);
        if (values == null || values.Length == 0)
            return new List<T>();

        return values.Select(item => Deserialize<T>(key, item)).ToList();
    }

    public async Task<bool> SetAddAsync<T>(string key, T value)
    {
        var serialized = Serialize(value);
        return await _database.SetAddAsync(key, serialized);
    }

    public async Task<bool> SetContainsAsync<T>(string key, T value)
    {
        var serialized = Serialize(value);
        return await _database.SetContainsAsync(key, serialized);
    }

    public async Task<List<T>> SetGetAllAsync<T>(string key)
    {
        var values = await _database.SetMembersAsync(key);
        if (values == null || values.Length == 0)
            return new List<T>();

        return values.Select(item => Deserialize<T>(key, item)).ToList();
    }

    private static string? Serialize<T>(T value)
    {
        if (EqualityComparer<T>.Default.Equals(value, default!))
            return null;

        if (value is string str)
            return str;

        return JsonConvert.SerializeObject(value, RedisJsonSettings.Settings);
    }

    private T Deserialize<T>(string key, RedisValue value)
    {
        if (!value.HasValue || value.IsNullOrEmpty)
            return default(T);

        var stringValue = value.ToString();

        if (typeof(T) == typeof(string))
            return (T)(object)stringValue;

        try
        {
            return JsonConvert.DeserializeObject<T>(stringValue, RedisJsonSettings.Settings);
        }
        catch (Exception ex)
        {
            _logger.LogError("Failed to deserialize Redis value for key {Key} as {Type} ({ExceptionType})", key, typeof(T).Name, ex.GetType().Name);
            return default(T);
        }
    }
}

