namespace QimErp.Shared.Common.Entities;

/// <summary>One row per (tenant, plugin); toggled only by the owning module's Enable/Disable Temporal activity.</summary>
public sealed class TenantPluginFlag : GuidAuditableEntity, ITenantWideEntity
{
    public string PluginKey { get; private set; } = string.Empty;
    public bool Enabled { get; private set; }
    public DateTime? EnabledAt { get; private set; }
    public DateTime? DisabledAt { get; private set; }

    private TenantPluginFlag() { }

    public static TenantPluginFlag Create(string tenantId, string pluginKey)
    {
        var flag = new TenantPluginFlag
        {
            Id = CreateId(),
            PluginKey = pluginKey,
        };

        flag.WithTenantId(tenantId);
        flag.AsActive();
        return flag;
    }

    public void Enable(DateTime enabledAt)
    {
        Enabled = true;
        EnabledAt = enabledAt;
        DisabledAt = null;
    }

    public void Disable(DateTime disabledAt)
    {
        Enabled = false;
        DisabledAt = disabledAt;
    }
}
