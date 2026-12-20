namespace QimErp.Shared.Common.Services.Workflow.Temporal.Approval;

public sealed class ApprovalWorkflowTerminationResult
{
    public bool   Success      { get; init; }
    public bool   AlreadyGone  { get; init; }
    public string? ErrorMessage { get; init; }
}

public interface IApprovalWorkflowTerminator
{
    /// <summary>Preferred over TerminateAsync: requests cancellation so the workflow can compensate.</summary>
    Task<ApprovalWorkflowTerminationResult> CancelAsync(
        string entityType,
        string entityId,
        string reason,
        string cancelledByEmail,
        CancellationToken cancellationToken = default);

    /// <summary>Forceful, no cleanup; use only when CancelAsync does not respond.</summary>
    Task<ApprovalWorkflowTerminationResult> TerminateAsync(
        string entityType,
        string entityId,
        string reason,
        string terminatedByEmail,
        CancellationToken cancellationToken = default);
}
