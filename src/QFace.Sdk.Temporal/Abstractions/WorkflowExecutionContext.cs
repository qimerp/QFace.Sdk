using Temporalio.Activities;

namespace QFace.Sdk.Temporal.Abstractions;

public sealed class WorkflowExecutionContext
{
    private WorkflowExecutionContext() { }

    /// <summary>Only valid inside an [Activity] method; throws InvalidOperationException otherwise.</summary>
    public static WorkflowExecutionContext Current
    {
        get
        {
            var ctx = ActivityExecutionContext.Current;
            return new WorkflowExecutionContext
            {
                _context = ctx
            };
        }
    }

    private ActivityExecutionContext _context = null!;

    /// <summary>"{WorkflowId}:{ActivityId}"; stable across retries of the same activity.</summary>
    public string IdempotencyToken =>
        $"{_context.Info.WorkflowId}:{_context.Info.ActivityId}";

    /// <summary>1-based; 2 or more means a retry.</summary>
    public int Attempt => _context.Info.Attempt;

    public bool IsRetry => _context.Info.Attempt > 1;

    public string? WorkflowId => _context.Info.WorkflowId;

    public string? WorkflowRunId => _context.Info.WorkflowRunId;

    public string ActivityType => _context.Info.ActivityType;

    public void Heartbeat(params object?[] details)
        => _context.Heartbeat(details);

    public CancellationToken CancellationToken => _context.CancellationToken;
}
