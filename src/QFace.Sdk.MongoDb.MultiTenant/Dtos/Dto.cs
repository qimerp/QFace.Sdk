namespace QFace.Sdk.MongoDb.MultiTenant.Dtos;

    public class TenantCreationRequest
    {
        public TenantInfo TenantInfo { get; set; } = new();
        
        public TenantAdminInfo AdminInfo { get; set; } = new();
        
        public TenantConfigurationInfo? Configuration { get; set; }
    }
    
    public class TenantInfo
    {
        /// <summary>Generated from Name when not provided.</summary>
        public string? Code { get; set; }
        
        public string Name { get; set; } = string.Empty;
        
        public string Description { get; set; } = string.Empty;
        
        public TenantType TenantType { get; set; } = TenantType.Shared;
        
        public ContactInfo? Contact { get; set; }
        
        public SubscriptionInfo? Subscription { get; set; }
    }
    
    public class TenantAdminInfo
    {
        public string Email { get; set; } = string.Empty;
        
        public string FullName { get; set; } = string.Empty;
        
        public string Password { get; set; } = string.Empty;
        
        public string? Username { get; set; }
        
        public bool SendWelcomeEmail { get; set; } = true;
    }
    
    public class TenantConfigurationInfo
    {
        public bool ProvisionImmediately { get; set; } = true;
        
        public Dictionary<string, string> Settings { get; set; } = new();
        
        public Dictionary<string, bool> FeatureFlags { get; set; } = new();
        
        public string? CustomDatabaseName { get; set; }
        
        public string? CustomConnectionString { get; set; }
    }