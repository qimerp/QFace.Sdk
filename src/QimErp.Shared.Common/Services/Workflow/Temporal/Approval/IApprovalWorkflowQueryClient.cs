namespace QimErp.Shared.Common.Services.Workflow.Temporal.Approval;

public sealed class ApprovalWorkflowStateResult
{
    public bool   Success      { get; init; }
    public bool   IsRunning    { get; init; }
    public bool   WorkflowGone { get; init; }
    public string? CurrentState { get; init; }
    public string? ErrorMessage { get; init; }
}

public interface IApprovalWorkflowQueryClient
{
    /// <summary>WorkflowGone=true when the workflow is not running (completed, rejected or not yet started).</summary>
    Task<ApprovalWorkflowStateResult> GetCurrentStateAsync(
        string entityType,
        string entityId,
        CancellationToken cancellationToken = default);

    Task<bool> IsRunningAsync(
        string entityType,
        string entityId,
        CancellationToken cancellationToken = default);
}
