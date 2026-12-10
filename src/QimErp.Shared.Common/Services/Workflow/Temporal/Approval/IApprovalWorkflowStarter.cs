namespace QimErp.Shared.Common.Services.Workflow.Temporal.Approval;

public sealed class ApprovalWorkflowStartResult
{
    public bool   Started        { get; init; }
    public bool   AlreadyRunning { get; init; }
    public string WorkflowId     { get; init; } = "";
    public string? ErrorMessage  { get; init; }
}

public interface IApprovalWorkflowStarter
{
    /// <summary>Idempotent: returns AlreadyRunning=true when a workflow is already running for the entity.</summary>
    Task<ApprovalWorkflowStartResult> StartAsync(
        ApprovalWorkflowInput input,
        CancellationToken cancellationToken = default);
}
