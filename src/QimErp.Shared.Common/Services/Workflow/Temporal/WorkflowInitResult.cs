namespace QimErp.Shared.Common.Services.Workflow.Temporal;

public class WorkflowInitResult
{
    public Guid RecordId { get; set; }

    public WorkflowDefinition Definition { get; set; } = new();
}
