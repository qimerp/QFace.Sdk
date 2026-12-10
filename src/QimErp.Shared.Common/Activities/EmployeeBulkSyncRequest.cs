#pragma warning disable CS0618 // Dual-publish bridge still references EmployeeChangedEvent
namespace QimErp.Shared.Common.Activities;

public class EmployeeBulkSyncRequest
{
    /// <summary>Legacy fat batch (dual-publish). Prefer <see cref="EmployeesV2"/>.</summary>
    public List<EmployeeChangedEvent> Employees { get; set; } = [];

    /// <summary>Ids-only batch. Keep under 200 entries to stay within Temporal payload limits.</summary>
    public List<EmployeeChangedEventV2> EmployeesV2 { get; set; } = [];

    public string TenantId { get; set; } = string.Empty;

    public string ImportJobId { get; set; } = string.Empty;
}
