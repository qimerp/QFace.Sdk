namespace QFace.Sdk.RedisCache.Models;

public class RedisCacheOptions
{
    public RedisProvider Provider { get; set; } = RedisProvider.StackExchange;
    
    /// <summary>Prefix applied by <see cref="Services.IRedisCacheService"/>; <see cref="Services.IGlobalRedisCacheService"/> ignores it</summary>
    public string KeyPrefix { get; set; } = "";
    
    public TimeSpan DefaultExpiration { get; set; } = TimeSpan.FromMinutes(30);
    
    /// <summary>Connection timeout in milliseconds.</summary>
    public int ConnectionTimeout { get; set; } = 30000;
    
    public UpstashOptions Upstash { get; set; } = new();
    
    public StackExchangeOptions StackExchange { get; set; } = new();
}

public class UpstashOptions
{
    public string Url { get; set; }
    
    public string Token { get; set; }
    
    public int RetryCount { get; set; } = 3;
    
    public int RetryBaseDelayMs { get; set; } = 1000;
}

public class StackExchangeOptions
{
    public string ConnectionString { get; set; } = "localhost:6379";
    
    /// <summary>Redis database number (0-15).</summary>
    public int Database { get; set; } = 0;
    
    /// <summary>Connection timeout in milliseconds.</summary>
    public int ConnectTimeout { get; set; } = 5000;
    
    /// <summary>Sync operation timeout in milliseconds.</summary>
    public int SyncTimeout { get; set; } = 5000;
    
    public bool AbortOnConnectFail { get; set; } = false;
}

public enum RedisProvider
{
    Upstash,
    
    StackExchange
}

