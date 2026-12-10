namespace QFace.Sdk.MongoDb.Config;

public class MongoDbOptions
{
    public string ConnectionString { get; set; }
    
    public string DatabaseName { get; set; }
    
    public string Username { get; set; }
    
    public string Password { get; set; }
    
    public string AuthDatabase { get; set; } = "admin";
    
    public int ConnectionTimeoutSeconds { get; set; } = 30;
    
    public int MaxConnectionAttempts { get; set; } = 3;
    
    public bool UseSsl { get; set; } = false;
    
    public CollectionNamingOptions CollectionNaming { get; set; } = new CollectionNamingOptions();
    
    public ConnectionPoolOptions ConnectionPool { get; set; } = new ConnectionPoolOptions();
    
    [JsonIgnore]
    public bool IsValid => !string.IsNullOrEmpty(ConnectionString) && !string.IsNullOrEmpty(DatabaseName);
}

public class CollectionNamingOptions
{
    /// <summary>Valid values: Plural, CamelCase, PluralCamelCase, Raw.</summary>
    public string Strategy { get; set; } = "Raw";
    
    public bool ForceLowerCase { get; set; } = false;
}

public class ConnectionPoolOptions
{
    public int MaxSize { get; set; } = 100;
    
    public int MinSize { get; set; } = 10;
    
    public int MaxConnectionLifeTimeMinutes { get; set; } = 30;
    
    public int WaitQueueTimeoutMilliseconds { get; set; } = 5000;
}