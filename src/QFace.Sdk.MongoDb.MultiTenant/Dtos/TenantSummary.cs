namespace QFace.Sdk.MongoDb.MultiTenant.Dtos;

public class TenantSummary
{
    public string Id { get; set; } = string.Empty;
        
    public string Code { get; set; } = string.Empty;
        
    public string Name { get; set; } = string.Empty;
        
    public string Role { get; set; } = string.Empty;
        
    public bool IsPrimary { get; set; }
}