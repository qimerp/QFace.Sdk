namespace QFace.Sdk.MongoDb.MultiTenant.Models;

    public class User : BaseDocument
    {
        public string Email { get; set; } = string.Empty;
        
        public string Username { get; set; } = string.Empty;
        
        public string FullName { get; set; } = string.Empty;
        
        public string PasswordHash { get; set; } = string.Empty;
        
        public string PasswordSalt { get; set; } = string.Empty;
        
        public bool IsEmailVerified { get; set; } = false;
        
        public bool IsSystemAdmin { get; set; } = false;
        
        public DateTime? LastPasswordChangeDate { get; set; }
        
        public string PhoneNumber { get; set; } = string.Empty;
        
        public bool IsPhoneVerified { get; set; } = false;
        
        public string? ProfilePictureUrl { get; set; }
        
        public Dictionary<string, string> Preferences { get; set; } = new();
        
        public Dictionary<string, string> Metadata { get; set; } = new();
    }
    
    
    public class RefreshToken : TenantBaseDocument
    {
        public string Token { get; set; } = string.Empty;
        
        public string UserId { get; set; } = string.Empty;
        
        public DateTime ExpiresAt { get; set; }
        
        public string ClientId { get; set; } = string.Empty;
        
        public string DeviceInfo { get; set; } = string.Empty;
        
        public string IpAddress { get; set; } = string.Empty;
        
        public bool IsRevoked { get; set; } = false;
        
        public DateTime? RevokedAt { get; set; }
        
        public string? RevocationReason { get; set; }
        
        public string? ReplacedByToken { get; set; }
        
        public new bool IsActive => !IsRevoked && ExpiresAt > DateTime.UtcNow;
    }