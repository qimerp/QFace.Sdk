namespace QFace.Sdk.Temporal.Abstractions;

public sealed class WorkflowTerminationResult
{
    public bool   Success      { get; init; }
    public bool   AlreadyGone  { get; init; } // already completed/terminated — not an error
    public string? ErrorMessage { get; init; }
}

public interface IWorkflowTerminator
{
    /// <summary>Graceful; the workflow can compensate. Returns AlreadyGone=true instead of throwing when the workflow is not found.</summary>
    Task<WorkflowTerminationResult> CancelAsync(
        string workflowId,
        string reason,
        CancellationToken cancellationToken = default);

    /// <summary>Immediate stop with no cleanup. Returns AlreadyGone=true instead of throwing when the workflow is not found.</summary>
    Task<WorkflowTerminationResult> TerminateAsync(
        string workflowId,
        string reason,
        CancellationToken cancellationToken = default);
}
