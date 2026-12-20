namespace QimErp.Shared.Common.Constants;

public static class SharedCacheKeys
{
    private const string Prefix = "qface:qimerp:";

    public static string TenantBranding(string tenantId)
        => $"{Prefix}{tenantId}:shared:tenant_branding";

    public static string TenantBranding(Guid tenantId)
        => TenantBranding(tenantId.ToString());

    // Keep the 1-year TTL: RequiredModuleMiddleware treats a missing entry as "module not installed" and 403s.
    public static string TenantModuleSnapshot(string tenantId)
        => $"{Prefix}{tenantId}:shared:tenant_module_snapshot";

    public static string TenantModuleSnapshot(Guid tenantId)
        => TenantModuleSnapshot(tenantId.ToString());

    // Same 1-year TTL reasoning as TenantModuleSnapshot. Read via ITenantPluginAccessService.
    public static string TenantPluginSnapshot(string tenantId)
        => $"{Prefix}{tenantId}:shared:tenant_plugin_snapshot";

    public static string TenantPluginSnapshot(Guid tenantId)
        => TenantPluginSnapshot(tenantId.ToString());

    public static string PlatformAIProviderConfig()
        => $"{Prefix}shared:platform_ai_provider_config";

    public static string TenantAIEffectivePolicy(string tenantId)
        => $"{Prefix}{tenantId}:shared:tenant_ai_effective_policy";

    public static string OperatorAIProviderConfig()
        => $"{Prefix}shared:operator_ai_provider_config";

    public static string TenantAIProviderConfig(string tenantId)
        => $"{Prefix}{tenantId}:shared:tenant_ai_provider_config";

    public static string TenantAIProviderConfig(Guid tenantId)
        => TenantAIProviderConfig(tenantId.ToString());

    public static string TenantMicrosoft365Config(string tenantId)
        => $"{Prefix}{tenantId}:shared:tenant_microsoft365_config";

    public static string TenantMicrosoft365Config(Guid tenantId)
        => TenantMicrosoft365Config(tenantId.ToString());

    public static string Microsoft365ConnectionCatalog(string tenantId)
        => $"microsoft365:catalog:v2:tenant:{tenantId}";

    public static string TenantGoogleWorkspaceConfig(string tenantId)
        => $"{Prefix}{tenantId}:shared:tenant_google_workspace_config";

    public static string TenantGoogleWorkspaceConfig(Guid tenantId)
        => TenantGoogleWorkspaceConfig(tenantId.ToString());
}
