namespace QFace.Sdk.MongoDb.Services;

public class MongoDbClientFactory : IMongoDbClientFactory
{
    private readonly MongoDbOptions _options;
    private readonly ILogger<MongoDbClientFactory> _logger;
    private readonly object _lock = new();
    private IMongoClient _client;
    private IMongoDatabase _database;

    public MongoDbClientFactory(
        IOptions<MongoDbOptions> options,
        ILogger<MongoDbClientFactory> logger)
    {
        _options = options.Value;
        _logger = logger;
        
        if (!_options.IsValid)
        {
            var error = "Invalid MongoDB configuration. ConnectionString and DatabaseName are required.";
            _logger.LogError(error);
            throw new InvalidOperationException(error);
        }
    }
    
    public IMongoClient GetClient()
    {
        if (_client == null)
        {
            lock (_lock)
            {
                if (_client == null)
                {
                    _client = CreateClient();
                }
            }
        }
        
        return _client;
    }
    
    public IMongoDatabase GetDatabase(string databaseName = null)
    {
        if (_database == null || !string.IsNullOrEmpty(databaseName))
        {
            lock (_lock)
            {
                if (_database == null || !string.IsNullOrEmpty(databaseName))
                {
                    var client = GetClient();
                    var dbName = databaseName ?? _options.DatabaseName;
                    _database = client.GetDatabase(dbName);
                    _logger.LogInformation("Connected to MongoDB database: {DatabaseName}", dbName);
                }
            }
        }
        
        return _database;
    }
    
    private IMongoClient CreateClient()
    {
        try
        {
            _logger.LogInformation("Creating MongoDB client with connection string: {ConnectionString}", 
                MaskConnectionString(_options.ConnectionString));
            
            var settings = MongoClientSettings.FromConnectionString(_options.ConnectionString);
            
            settings.ConnectTimeout = TimeSpan.FromSeconds(_options.ConnectionTimeoutSeconds);
            settings.MaxConnectionPoolSize = _options.ConnectionPool.MaxSize;
            settings.MinConnectionPoolSize = _options.ConnectionPool.MinSize;
            settings.MaxConnectionLifeTime = TimeSpan.FromMinutes(_options.ConnectionPool.MaxConnectionLifeTimeMinutes);
            settings.WaitQueueTimeout = TimeSpan.FromMilliseconds(_options.ConnectionPool.WaitQueueTimeoutMilliseconds);
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(_options.ConnectionTimeoutSeconds);
            settings.UseTls = _options.UseSsl;
            
            settings.ClusterConfigurator = builder =>
            {
                builder.Subscribe<MongoDB.Driver.Core.Events.ClusterClosedEvent>(e =>
                {
                    _logger.LogInformation("MongoDB cluster closed: {ClusterId}", e.ClusterId);
                });
                
                builder.Subscribe<MongoDB.Driver.Core.Events.ClusterOpeningEvent>(e =>
                {
                    _logger.LogInformation("MongoDB cluster opening: {ClusterId}", e.ClusterId);
                });
                
                builder.Subscribe<MongoDB.Driver.Core.Events.ConnectionPoolOpenedEvent>(e =>
                {
                    _logger.LogInformation("MongoDB connection pool opened: {ServerId}", e.ServerId);
                });
                
                builder.Subscribe<MongoDB.Driver.Core.Events.ServerHeartbeatFailedEvent>(e =>
                {
                    _logger.LogWarning("MongoDB server heartbeat failed: {ServerId}, {Exception}", 
                        e.ServerId, e.Exception.Message);
                });
            };
            
            return new MongoClient(settings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating MongoDB client");
            throw;
        }
    }
    
    private string MaskConnectionString(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
        {
            return connectionString;
        }
        
        return System.Text.RegularExpressions.Regex.Replace(
            connectionString,
            "(?<=mongodb://[^:]+:)[^@]+(?=@)",
            "********"
        );
    }
}

public interface IMongoDbClientFactory
{
    IMongoClient GetClient();
    
    /// <summary>Null uses the configured database.</summary>
    IMongoDatabase GetDatabase(string databaseName = null);
}