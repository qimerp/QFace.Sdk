using QFace.Sdk.Temporal.Interceptors;

namespace QimErp.Shared.Common.Services.MultiTenancy;

public interface ITenantContext
{
    string? TenantId { get; }
    void SetTenant(string? tenantId);
}

/// <summary>Ambient tenant read by EF query filters and stamped on outbound Temporal starts; backed by a static AsyncLocal.</summary>
public class TenantContext : ITenantContext, ITenantScopeSetter, IAmbientTenantAccessor
{
    private static readonly AsyncLocal<string?> _tenantId = new();

    public string? TenantId => _tenantId.Value;

    public void SetTenant(string? tenantId)
    {
        _tenantId.Value = tenantId;
    }

    void ITenantScopeSetter.SetTenantScope(string? tenantId) => SetTenant(tenantId);
    void ITenantScopeSetter.ClearTenantScope() => SetTenant(null);
}

public class DesignTimeTenantContext : ITenantContext
{
    public string? TenantId => null;
    
    public void SetTenant(string? tenantId) { }
}

