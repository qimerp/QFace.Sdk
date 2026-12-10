using QFace.Sdk.Temporal.Abstractions;
using QFace.Sdk.Temporal.Helpers;

namespace QimErp.Shared.Common.Services.Workflow.Temporal.Approval;

internal sealed class ApprovalWorkflowTerminator(
    IWorkflowTerminator terminator,
    ILogger<ApprovalWorkflowTerminator> logger) : IApprovalWorkflowTerminator
{
    public async Task<ApprovalWorkflowTerminationResult> CancelAsync(
        string entityType,
        string entityId,
        string reason,
        string cancelledByEmail,
        CancellationToken cancellationToken = default)
    {
        var workflowId = TemporalNaming.WorkflowId("approval", entityType, entityId);

        logger.LogInformation(
            "Cancelling. WorkflowId={WorkflowId}, Reason={Reason}, By={By}",
            workflowId, reason, cancelledByEmail);

        var result = await terminator.CancelAsync(workflowId, reason, cancellationToken);

        // Temporal only: the caller must mark the Platform Workflow record Cancelled in the same operation.

        return new ApprovalWorkflowTerminationResult
        {
            Success      = result.Success,
            AlreadyGone  = result.AlreadyGone,
            ErrorMessage = result.ErrorMessage
        };
    }

    public async Task<ApprovalWorkflowTerminationResult> TerminateAsync(
        string entityType,
        string entityId,
        string reason,
        string terminatedByEmail,
        CancellationToken cancellationToken = default)
    {
        var workflowId = TemporalNaming.WorkflowId("approval", entityType, entityId);

        logger.LogWarning(
            "TERMINATING. WorkflowId={WorkflowId}, Reason={Reason}, By={By}",
            workflowId, reason, terminatedByEmail);

        var result = await terminator.TerminateAsync(workflowId, reason, cancellationToken);

        return new ApprovalWorkflowTerminationResult
        {
            Success      = result.Success,
            AlreadyGone  = result.AlreadyGone,
            ErrorMessage = result.ErrorMessage
        };
    }
}
