#pragma warning disable CS0618 // Dual-publish bridge still references EmployeeChangedEvent
namespace QimErp.Shared.Common.Activities;

public enum EmployeeSyncOperation { Created, Updated, Deleted, Terminated }

public class EmployeeSyncRequest
{
    public EmployeeSyncOperation Operation { get; set; }

    /// <summary>Legacy fat payload still read by unmigrated consumers (e.g. IAM). Prefer <see cref="EmployeeV2"/>.</summary>
    public EmployeeChangedEvent? Employee { get; set; }

    /// <summary>Ids-only employee change. Populated for Created/Updated/Terminated.</summary>
    public EmployeeChangedEventV2? EmployeeV2 { get; set; }

    public Guid EmployeeId { get; set; }

    public string TenantId { get; set; } = string.Empty;

    /// <summary>Only the legacy Deleted path reads this, for the IAM lookup.</summary>
    public string EmployeeEmail { get; set; } = string.Empty;

    /// <summary>Tenant installed modules — loaded by orchestrator when not supplied by caller.</summary>
    public List<string>? SelectedModules { get; set; }

    /// <summary>Optional subset of activity suffixes (e.g. "IAM", "Payroll") for targeted Repair sync runs.</summary>
    public List<string>? TargetModules { get; set; }
}
