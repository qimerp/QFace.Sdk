namespace QFace.Sdk.Elasticsearch.Services;

public class ElasticsearchClientFactory : IElasticsearchClientFactory
{
    private readonly ElasticsearchOptions _options;
    private readonly ILogger<ElasticsearchClientFactory> _logger;
    private readonly object _lock = new object();
    private IOpenSearchClient _client;

    public ElasticsearchClientFactory(
        IOptions<ElasticsearchOptions> options,
        ILogger<ElasticsearchClientFactory> logger)
    {
        _options = options.Value;
        _logger = logger;
        
        if (!_options.IsValid)
        {
            var error = "Invalid OpenSearch configuration. NodeUrls is required.";
            _logger.LogError(error);
            throw new InvalidOperationException(error);
        }
    }
    
    public IOpenSearchClient GetClient()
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
    
    private IOpenSearchClient CreateClient()
    {
        try
        {
            _logger.LogInformation("Creating OpenSearch/Elasticsearch client with nodes: {NodeUrls}", 
                MaskConnectionString(_options.NodeUrls));
            
            var uris = _options.Nodes.Select(node => new Uri(node.Trim())).ToArray();
            var connectionPool = new StaticConnectionPool(uris);
            
            var settings = new ConnectionSettings(connectionPool);
            
            if (!string.IsNullOrEmpty(_options.Username) && !string.IsNullOrEmpty(_options.Password))
            {
                settings = settings.BasicAuthentication(_options.Username, _options.Password);
            }
            else if (!string.IsNullOrEmpty(_options.ApiKey))
            {
                var apiKeyParts = _options.ApiKey.Split(':');
                if (apiKeyParts.Length == 2)
                {
                    settings = settings.ApiKeyAuthentication(apiKeyParts[0], apiKeyParts[1]);
                }
                else
                {
                    _logger.LogWarning("Invalid API Key format. Expected 'id:api_key'");
                }
            }
            
            if (!string.IsNullOrEmpty(_options.DefaultIndexPrefix))
            {
                settings = settings.DefaultIndex(_options.DefaultIndexPrefix);
            }
            
            if (_options.EnableSsl)
            {
                if (!_options.ValidateSslCertificate)
                {
                    settings = settings.ServerCertificateValidationCallback((_, __, ___, ____) => true);
                }
            }
            
            settings = settings
                .RequestTimeout(TimeSpan.FromSeconds(_options.RequestTimeoutSeconds))
                .PingTimeout(TimeSpan.FromSeconds(_options.ConnectionTimeoutSeconds))
                .MaximumRetries(_options.MaxRetries)
                .MaxRetryTimeout(TimeSpan.FromSeconds(_options.RetryTimeoutSeconds));
            
            if (_options.Sniffing.Enabled)
            {
                settings = settings
                    .SniffOnStartup(_options.Sniffing.SniffOnStartup)
                    .SniffOnConnectionFault(_options.Sniffing.SniffOnConnectionFailure)
                    .SniffLifeSpan(TimeSpan.FromSeconds(_options.Sniffing.IntervalSeconds));
            }
            
            if (_options.EnableDebugMode)
            {
                settings = settings
                    .DisableDirectStreaming()
                    .EnableDebugMode()
                    .OnRequestCompleted(details =>
                    {
                        _logger.LogDebug("OpenSearch Request: {Request}", details.DebugInformation);
                    });
            }
            
            var client = new OpenSearchClient(settings);
            
            var pingResponse = client.Ping();
            if (!pingResponse.IsValid)
            {
                _logger.LogWarning("OpenSearch ping failed: {Error}", 
                    pingResponse.DebugInformation);
            }
            else
            {
                _logger.LogInformation("Successfully connected to OpenSearch/Elasticsearch cluster");
            }
            
            return client;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating OpenSearch client");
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
            "(?<=//[^:]+:)[^@]+(?=@)",
            "********"
        );
    }
}