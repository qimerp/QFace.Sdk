#pragma warning disable CS0618
using System.Text.Json.Serialization;

namespace QimErp.Shared.Common.Activities;

public class EmployeeBulkSyncRequest
{
    public List<EmployeeChangedEvent> Employees { get; set; } = [];

    [JsonPropertyName("employeesV2")]
    public List<EmployeeSyncEvent> SyncEvents { get; set; } = [];

    public string TenantId { get; set; } = string.Empty;

    public string ImportJobId { get; set; } = string.Empty;
}
