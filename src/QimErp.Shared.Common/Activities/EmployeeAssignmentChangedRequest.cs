namespace QimErp.Shared.Common.Activities;

public class EmployeeAssignmentChangedRequest
{
    /// <summary>"JobTitleChanged", "OrganizationalUnitChanged", "StationChanged" or "JobStatusChanged"; selects which field group is populated.</summary>
    public string EventType { get; set; } = string.Empty;

    public Guid EmployeeId { get; set; }
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Resolved by orchestrator from IAM; activities no-op when target module is not installed.</summary>
    public List<string>? SelectedModules { get; set; }

    public Guid? NewJobTitleId   { get; set; }
    public string? NewJobTitleName { get; set; }
    public string? NewJobTitleCode { get; set; }
    public Guid? OldJobTitleId   { get; set; }

    public Guid? NewOrgUnitId   { get; set; }
    public string? NewOrgUnitName { get; set; }
    public string? NewOrgUnitCode { get; set; }
    public Guid? OldOrgUnitId   { get; set; }

    public Guid? NewStationId   { get; set; }
    public string? NewStationName { get; set; }
    public string? NewStationCode { get; set; }
    public Guid? OldStationId   { get; set; }

    public Guid? NewJobStatusId   { get; set; }
    public string? NewJobStatusName { get; set; }
    public string? NewJobStatusCode { get; set; }
    public Guid? OldJobStatusId   { get; set; }
}
