#pragma warning disable CS0618
using System.Text.Json.Serialization;

namespace QimErp.Shared.Common.Activities;

public enum EmployeeSyncOperation { Created, Updated, Deleted, Terminated }

public class EmployeeSyncRequest
{
    public EmployeeSyncOperation Operation { get; set; }

    public EmployeeChangedEvent? Employee { get; set; }

    [JsonPropertyName("employeeV2")]
    public EmployeeSyncEvent? SyncEvent { get; set; }

    public Guid EmployeeId { get; set; }

    public string TenantId { get; set; } = string.Empty;

    public string EmployeeEmail { get; set; } = string.Empty;

    public List<string>? SelectedModules { get; set; }

    public List<string>? TargetModules { get; set; }
}
