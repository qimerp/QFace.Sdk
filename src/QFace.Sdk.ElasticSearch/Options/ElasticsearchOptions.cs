using System.Text.Json.Serialization;

namespace QFace.Sdk.Elasticsearch.Options;

public class ElasticsearchOptions
{
    /// <summary>Comma-separated node URLs.</summary>
    public string NodeUrls { get; set; } = string.Empty;
    
    public string DefaultIndexPrefix { get; set; } = string.Empty;
    
    public string Username { get; set; } = string.Empty;
    
    public string Password { get; set; } = string.Empty;
    
    /// <summary>Alternative to Username/Password.</summary>
    public string ApiKey { get; set; } = string.Empty;
    
    public bool EnableSsl { get; set; } = true;
    
    public bool ValidateSslCertificate { get; set; } = true;
    
    public int ConnectionTimeoutSeconds { get; set; } = 30;
    
    public int RequestTimeoutSeconds { get; set; } = 30;
    
    public int MaxRetries { get; set; } = 3;
    
    public int RetryTimeoutSeconds { get; set; } = 60;
    
    public bool EnableDebugMode { get; set; } = false;
    
    public SniffingOptions Sniffing { get; set; } = new SniffingOptions();
    
    public IndexNamingOptions IndexNaming { get; set; } = new IndexNamingOptions();
    
    [JsonIgnore]
    public bool IsValid => !string.IsNullOrEmpty(NodeUrls);
    
    [JsonIgnore]
    public string[] Nodes => NodeUrls.Split(',', StringSplitOptions.RemoveEmptyEntries);
}