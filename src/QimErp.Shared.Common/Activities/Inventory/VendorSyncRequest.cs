using QimErp.Shared.Common.Events;

namespace QimErp.Shared.Common.Activities.Inventory;

public class VendorSyncRequest
{
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Finance's owning company. Top level so the activity interceptor scopes the consumer; empty means shared by the whole tenant.</summary>
    public string CompanyId { get; set; } = string.Empty;

    /// <summary>False when the producer predates <see cref="CompanyId"/>, so an empty company must not be read as shared.</summary>
    public bool CompanyStated { get; set; }

    public VendorChangedEvent Changed { get; set; } = null!;

    /// <summary>Resolved by orchestrator from IAM; activities no-op when target module is not installed.</summary>
    public List<string>? SelectedModules { get; set; }
}
