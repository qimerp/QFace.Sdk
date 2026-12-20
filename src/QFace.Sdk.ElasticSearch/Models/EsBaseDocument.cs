using OpenSearch.Client;

namespace QFace.Sdk.Elasticsearch.Models;

public abstract class EsBaseDocument
{
    [Keyword]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    
    [Date]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    
    [Keyword]
    public string CreatedBy { get; set; } = string.Empty;
    
    [Date]
    public DateTime LastModifiedDate { get; set; } = DateTime.UtcNow;
    
    [Keyword]
    public string LastModifiedBy { get; set; } = string.Empty;
    
    [Boolean]
    public bool IsActive { get; set; } = true;
    
    [Ignore]
    public double? Score { get; set; }
}