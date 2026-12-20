namespace QFace.Sdk.Temporal.Abstractions;

public sealed class WorkflowQueryResult<T>
{
    public bool   Success      { get; init; }
    public T?     Value        { get; init; }
    public bool   WorkflowGone { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>Callers never receive raw Temporalio exceptions.</summary>
public interface IWorkflowQueryClient
{
    /// <summary>Returns WorkflowGone=true when the workflow is not found or already completed.</summary>
    Task<WorkflowQueryResult<TResult>> QueryAsync<TResult>(
        string workflowId,
        string queryName,
        CancellationToken cancellationToken = default);

    Task<bool> IsRunningAsync(
        string workflowId,
        CancellationToken cancellationToken = default);
}
