namespace QimErp.Shared.Common.Services.Workflow;

public class WorkflowEventMessage
{
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string WorkflowCode { get; set; } = string.Empty;
    public string WorkflowId { get; set; } = string.Empty;
    public string? RequiredApprovalLevel { get; set; }
    public string? InitiatedBy { get; set; }
    public string Module { get; set; } = string.Empty;
    public Dictionary<string, object> EntityData { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? CompanyId { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string? TriggeredBy { get; set; }
    public string? UserName { get; set; }
    public string? CurrentState { get; set; }
    public string? NextStepCode { get; set; }

    public string? SubjectContextType { get; set; }

    public string? SubjectContextId { get; set; }

    public List<Guid>? ExcludedApproverEmployeeIds { get; set; }
}
