using System.Linq.Expressions;

namespace QFace.Sdk.Temporal.Abstractions;

public sealed class WorkflowStartResult
{
    public string WorkflowId  { get; init; } = "";
    public string RunId       { get; init; } = "";

    /// <summary>Always false for SignalWithStartAsync: the Temporalio client discards the server's started flag.</summary>
    public bool   AlreadyRunning { get; init; }
}

public interface IWorkflowStarter
{
    /// <summary>Returns AlreadyRunning=true instead of throwing when the workflow ID is already running.</summary>
    Task<WorkflowStartResult> StartOrIgnoreAsync<TWorkflow>(
        string workflowId,
        string taskQueue,
        Expression<Func<TWorkflow, Task>> startExpression,
        CancellationToken cancellationToken = default);

    Task<WorkflowStartResult> StartOrIgnoreAsync<TWorkflow>(
        string workflowId,
        string taskQueue,
        Expression<Func<TWorkflow, Task>> startExpression,
        WorkflowStartLimits limits,
        CancellationToken cancellationToken = default);

    /// <summary>Throws WorkflowAlreadyStartedException when the workflow ID is already running.</summary>
    Task<WorkflowStartResult> StartOrRaiseAsync<TWorkflow>(
        string workflowId,
        string taskQueue,
        Expression<Func<TWorkflow, Task>> startExpression,
        CancellationToken cancellationToken = default);

    /// <summary>Starts the workflow if needed and delivers the signal in one server call, so the signal is never lost; AlreadyRunning is always false.</summary>
    Task<WorkflowStartResult> SignalWithStartAsync<TWorkflow>(
        string workflowId,
        string taskQueue,
        Expression<Func<TWorkflow, Task>> startExpression,
        Expression<Func<TWorkflow, Task>> signalExpression,
        CancellationToken cancellationToken = default);
}
