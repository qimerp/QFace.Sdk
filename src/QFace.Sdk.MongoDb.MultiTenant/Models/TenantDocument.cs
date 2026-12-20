namespace QFace.Sdk.MongoDb.MultiTenant.Models;

public class Tenant : BaseDocument
{
    public string Code { get; set; } = string.Empty;
        
    public string Name { get; set; } = string.Empty;
        
    public string Description { get; set; } = string.Empty;
        
    public bool IsProvisioned { get; set; }
        
    public DateTime? ProvisionedDate { get; set; }
        
    public TenantType TenantType { get; set; } = TenantType.Shared;
        
    /// <summary>Null uses the default connection string.</summary>
    public string? ConnectionString { get; set; }
        
    public string? DatabaseName { get; set; }
        
    public SubscriptionInfo Subscription { get; set; } = new();
        
    public ContactInfo Contact { get; set; } = new();
        
    public Dictionary<string, string> Settings { get; set; } = new();
        
    public Dictionary<string, bool> FeatureFlags { get; set; } = new();
}

public enum TenantType
{
    Dedicated,
        
    Shared,
        
    System
}


public class TenantUser : TenantBaseDocument
{
    public string UserId { get; set; } = string.Empty;

        
    public string Role { get; set; } = "User";
        
    public List<string> Permissions { get; set; } = new();
        
    public DateTime AddedDate { get; set; } = DateTime.UtcNow;
        
    public string AddedBy { get; set; } = string.Empty;
        
    public bool IsPrimaryTenant { get; set; }
    
    
    
        
        public DateTime? LastLoginDate { get; set; }
        
        public int FailedLoginAttempts { get; set; } = 0;
        
        public bool IsLocked { get; set; } = false;
        
        public DateTime? LockExpiryDate { get; set; }
        
        public bool RequiresMfa { get; set; } = false;
        
        public bool MfaConfigured { get; set; } = false;
        
        /// <summary>Stored encrypted.</summary>
        public string? MfaSecretKey { get; set; }
        
        public Dictionary<string, string> UserSettings { get; set; } = new();
        
        public DateTime? AccessExpiryDate { get; set; }
        
        public bool HasAcceptedTerms { get; set; } = false;
        
        public DateTime? TermsAcceptedDate { get; set; }
        
        public string? AcceptedTermsVersion { get; set; }
        
        public bool IsCurrentlyLocked()
        {
            if (!IsLocked) return false;
            if (!LockExpiryDate.HasValue) return true;
            return LockExpiryDate.Value > DateTime.UtcNow;
        }
        
        public bool HasAccessExpired()
        {
            if (!AccessExpiryDate.HasValue) return false;
            return AccessExpiryDate.Value < DateTime.UtcNow;
        }
        
        public void RecordSuccessfulLogin()
        {
            LastLoginDate = DateTime.UtcNow;
            FailedLoginAttempts = 0;
            IsLocked = false;
            LockExpiryDate = null;
        }
        
        /// <summary>Locks the account for lockoutMinutes once maxAttempts is reached; returns true when the account is now locked.</summary>
        public bool RecordFailedLogin(int maxAttempts = 5, int lockoutMinutes = 15)
        {
            FailedLoginAttempts++;
            
            if (FailedLoginAttempts >= maxAttempts)
            {
                IsLocked = true;
                LockExpiryDate = DateTime.UtcNow.AddMinutes(lockoutMinutes);
                return true;
            }
            
            return false;
        }
}