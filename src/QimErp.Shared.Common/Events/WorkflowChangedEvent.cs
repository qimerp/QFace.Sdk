namespace QimErp.Shared.Common.Events;

public class WorkflowChangedEvent : DomainEvent
{
    public string WorkflowCode { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public WorkflowChangeAction Action { get; set; }

    public WorkflowDefinition WorkflowDefinition { get; set; } = new();

    public bool IsActive { get; set; } = true;

    public new int Version { get; set; } = 1;

    public Guid TemplateId { get; set; }

    public string? EntityType { get; set; }

    public WorkflowChangedEvent()
    {
    }

    public WorkflowChangedEvent(
        string tenantId,
        string userEmail,
        string? triggeredBy = null,
        string? userName = null)
        : base(tenantId, userEmail, triggeredBy, userName)
    {
    }

    public static WorkflowChangedEvent Create(
        string tenantId,
        string userEmail,
        string workflowCode,
        string category,
        WorkflowChangeAction action,
        WorkflowDefinition workflowDefinition,
        bool isActive,
        int version,
        Guid templateId,
        string? entityType = null,
        string? triggeredBy = null,
        string? userName = null)
    {
        return new WorkflowChangedEvent(tenantId, userEmail, triggeredBy, userName)
        {
            WorkflowCode = workflowCode,
            Category = category,
            Action = action,
            WorkflowDefinition = workflowDefinition,
            IsActive = isActive,
            Version = version,
            TemplateId = templateId,
            EntityType = entityType
        };
    }
}

public enum WorkflowChangeAction
{
    Created,
    Updated,
    Deleted,
    Activated,
    Deactivated
}

