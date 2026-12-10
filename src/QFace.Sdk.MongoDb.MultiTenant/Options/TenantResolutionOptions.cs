namespace QFace.Sdk.MongoDb.MultiTenant.Middleware
{
    public class TenantResolutionOptions
    {
        public bool UseRouteResolution { get; set; } = false;
        
        public bool UseHeaderResolution { get; set; } = false;
        
        public bool UseQueryStringResolution { get; set; } = false;
        
        public bool UseCookieResolution { get; set; } = false;
        
        /// <summary>Honour route/header/query/cookie tenant hints when the request has no claim tenant, including authenticated users without a tenant claim.</summary>
        public bool AllowUnauthenticatedTenantHints { get; set; } = false;

        public bool UseAuthClaimResolution { get; set; } = true;
        
        /// <summary>Claim names checked for the tenant id, in priority order.</summary>
        public List<string> TenantIdClaimNames { get; set; } = new()
        {
            "tenant_id",
            "tenantId",
            "tid"
        };
        
        /// <summary>Claim names checked for the tenant code, in priority order.</summary>
        public List<string> TenantCodeClaimNames { get; set; } = new()
        {
            "tenant_code",
            "tenantCode",
            "tcode"
        };
        
        public bool IncludeTenantInfoInResponse { get; set; } = true;
        
        public bool RequireTenant { get; set; } = true;
        
        public bool RejectInvalidTenants { get; set; } = true;
        
        public bool RejectUnprovisionedTenants { get; set; } = true;
        
        /// <summary>True returns 500 on a resolution error; false rethrows. Neither continues without a tenant.</summary>
        public bool FailOnResolutionError { get; set; } = true;
        
        public List<string> ExcludedPaths { get; set; } = new()
        {
            "/health",
            "/metrics",
            "/.well-known",
            "/favicon.ico"
        };
        
        public List<string> TenantExemptPaths { get; set; } = new()
        {
            "/api/tenants",
            "/api/auth"
        };
    }
}