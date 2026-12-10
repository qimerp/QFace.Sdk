namespace QFace.Sdk.MongoDb.MultiTenant.Dtos;

public class TenantCreationResult
{
    public bool Success { get; set; }
        
    public string? ErrorMessage { get; set; }
        
    public string? TenantId { get; set; }
        
    public string? TenantCode { get; set; }
        
    public string? TenantName { get; set; }
        
    public string? AdminUserId { get; set; }
        
    public string? AdminEmail { get; set; }
        
    public bool IsProvisioned { get; set; }
        
    public static TenantCreationResult Failed(string errorMessage)
    {
        return new TenantCreationResult
        {
            Success = false,
            ErrorMessage = errorMessage
        };
    }
}