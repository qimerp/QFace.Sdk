namespace QFace.Sdk.Elasticsearch.Options;

public class SniffingOptions
{
    public bool Enabled { get; set; } = false;
    
    public int IntervalSeconds { get; set; } = 60;
    
    public bool SniffOnStartup { get; set; } = false;
    
    public bool SniffOnConnectionFailure { get; set; } = true;
}

public class IndexNamingOptions
{
    /// <summary>Valid values: Raw, LowerCase, PrefixedLowerCase.</summary>
    public string Strategy { get; set; } = "PrefixedLowerCase";
    
    /// <summary>True uses the .NET type name; false uses the [ElasticsearchType] name.</summary>
    public bool UseTypeNameAsDefault { get; set; } = true;
    
    public bool IncludeEnvironmentName { get; set; } = true;
    
    public string EnvironmentName { get; set; } = "dev";
}