namespace QimErp.Shared.Common.Services.Workflow.Temporal.Approval;

public sealed class ApprovalSignalResult
{
    public bool   Success      { get; init; }
    public bool   WorkflowGone { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>WorkflowGone=true means the workflow completed, was terminated or never started; the caller decides whether that is an error.</summary>
public interface IApprovalWorkflowSignaller
{
    Task<ApprovalSignalResult> ApproveStepAsync(
        string entityType,
        string entityId,
        ApprovalSignal signal,
        CancellationToken cancellationToken = default);

    Task<ApprovalSignalResult> RejectStepAsync(
        string entityType,
        string entityId,
        ApprovalSignal signal,
        CancellationToken cancellationToken = default);

    /// <summary>The workflow ends as Returned; resubmission starts a fresh instance.</summary>
    Task<ApprovalSignalResult> ReturnStepAsync(
        string entityType,
        string entityId,
        ApprovalSignal signal,
        CancellationToken cancellationToken = default);

    Task<ApprovalSignalResult> ReassignStepAsync(
        string entityType,
        string entityId,
        string stepCode,
        string newApproverId,
        string? comment,
        ApprovalSignal signal,
        CancellationToken cancellationToken = default);
}

public class ReassignSignal
{
    public string StepCode { get; set; } = "";
    public string NewApproverId { get; set; } = "";
    public string? Comment { get; set; }
    public string ReassignedBy { get; set; } = "";
    public string? ReassignedByName { get; set; }
    public string? ReassignedById { get; set; }
    public DateTime ActedAt { get; set; } = DateTime.UtcNow;
}
