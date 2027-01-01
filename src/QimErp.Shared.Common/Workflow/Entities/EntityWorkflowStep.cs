namespace QimErp.Shared.Common.Workflow.Entities;

public class EntityWorkflowStep : GuidAuditableEntity, ITenantWideEntity
{
    public string WorkflowCode { get; set; } = string.Empty;

    public string EntityType { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public WorkflowDefinition WorkflowDefinition { get; set; } = new();

    public int DefinitionVersion { get; set; } = 1;

    public Guid? TemplateId { get; set; }
}

