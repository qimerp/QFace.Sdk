namespace QFace.Sdk.Temporal.Abstractions;

public sealed class WorkflowSignalResult
{
    public bool   Success       { get; init; }
    public bool   WorkflowGone  { get; init; } // completed, terminated, or never started
    public string? ErrorMessage  { get; init; }
}

/// <summary>Callers never receive raw Temporalio exceptions.</summary>
public interface IWorkflowSignaller
{
    /// <summary>Returns WorkflowGone=true instead of throwing when the workflow is not found, completed or terminated.</summary>
    Task<WorkflowSignalResult> SendSignalAsync(
        string workflowId,
        string signalName,
        object payload,
        CancellationToken cancellationToken = default);

    Task<WorkflowSignalResult> SendSignalAsync(
        string workflowId,
        string signalName,
        CancellationToken cancellationToken = default);
}
