namespace QimErp.Shared.Common.Services.Workflow.Temporal;

/// <summary>Serialised into Temporal history: keep every property serialisation-safe (no circular refs).</summary>
public class ApprovalWorkflowInput
{
    /// <summary>Matches CurrentWorkflowHistoryId set on the entity by the interceptor.</summary>
    public string WorkflowId { get; set; } = "";

    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string WorkflowCode { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string Module { get; set; } = "";
    public string? InitiatedBy { get; set; }
    public string? InitiatedByName { get; set; }
    public string? InitiatedByImage { get; set; }
    /// <summary>Initiator's resolved Employee Id (Guid string). Empty for system actors.</summary>
    public string? InitiatedByEmployeeId { get; set; }

    public string? CurrentState { get; set; }

    public string? SubjectContextType { get; set; }

    public string? SubjectContextId { get; set; }

    public string? LastApprovedBy { get; set; }
    public string? LastApprovedByName { get; set; }
    public string? LastApprovedById { get; set; }

    /// <summary>Entity snapshot with camelCase keys, captured at workflow start.</summary>
    public Dictionary<string, object> EntityData { get; set; } = new();

    public static ApprovalWorkflowInput From(WorkflowEventMessage message) => new()
    {
        WorkflowId      = message.WorkflowId,
        EntityType      = message.EntityType,
        EntityId        = message.EntityId,
        EntityName      = message.EntityName,
        WorkflowCode    = message.WorkflowCode,
        TenantId        = message.TenantId,
        Module          = message.Module,
        InitiatedBy     = message.InitiatedBy,
        InitiatedByName = message.UserName,
        CurrentState    = message.CurrentState,
        SubjectContextType = message.SubjectContextType,
        SubjectContextId   = message.SubjectContextId,
        EntityData      = message.EntityData ?? new Dictionary<string, object>()
    };
}
