namespace QFace.Sdk.MongoDb.MultiTenant.Dtos;

public class AuthResult
{
    public bool IsSuccess { get; set; }
        
    public string? ErrorMessage { get; set; }
        
    public string? UserId { get; set; }
        
    public string? FullName { get; set; }
        
    public string? Email { get; set; }
        
    public string? TenantId { get; set; }
        
    public string? TenantCode { get; set; }
        
    public string? TenantName { get; set; }
        
    public string? AccessToken { get; set; }
        
    public DateTime? AccessTokenExpiresAt { get; set; }
        
    public string? RefreshToken { get; set; }
        
    public string? Role { get; set; }
        
    public List<string> Permissions { get; set; } = new();
        
    public bool RequiresMfa { get; set; }
        
    public bool MfaVerified { get; set; }
        
    public List<TenantSummary> AvailableTenants { get; set; } = new();
        
    public static AuthResult Failed(string errorMessage)
    {
        return new AuthResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}