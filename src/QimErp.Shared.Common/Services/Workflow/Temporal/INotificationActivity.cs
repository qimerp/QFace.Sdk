using Temporalio.Activities;

namespace QimErp.Shared.Common.Services.Workflow.Temporal;

public interface INotificationActivity
{
    [Activity]
    Task NotifyStepApproversAsync(
        ApprovalWorkflowInput input,
        WorkflowStep step,
        WorkflowDefinition definition,
        List<ResolvedApprover> resolvedApprovers);

    [Activity]
    Task SendRequesterStepUpdateAsync(
        ApprovalWorkflowInput input,
        WorkflowStep approvedStep,
        ApprovalSignal signal,
        WorkflowDefinition definition,
        bool isLastStep,
        List<ResolvedApprover>? nextStepApprovers);

    [Activity]
    Task SendCompletionNotificationAsync(
        ApprovalWorkflowInput input,
        WorkflowDefinition definition);

    [Activity]
    Task SendRejectionNotificationAsync(
        ApprovalWorkflowInput input,
        WorkflowStep rejectedAtStep,
        ApprovalSignal signal,
        WorkflowDefinition definition);

    [Activity]
    Task SendReturnNotificationAsync(
        ApprovalWorkflowInput input,
        WorkflowStep returnedAtStep,
        ApprovalSignal signal,
        WorkflowDefinition definition);

    [Activity]
    Task SendTimeoutEscalationAsync(
        ApprovalWorkflowInput input,
        WorkflowStep timedOutStep,
        WorkflowDefinition definition);

    [Activity]
    Task SendWorkflowStartNotificationsAsync(
        ApprovalWorkflowInput input,
        WorkflowDefinition definition,
        WorkflowStep firstStep,
        List<ResolvedApprover> resolvedObservers,
        List<ResolvedApprover> firstStepApprovers);

    [Activity]
    Task SendStepObserverNotificationsAsync(
        ApprovalWorkflowInput input,
        WorkflowStep approvedOrRejectedStep,
        ApprovalSignal signal,
        WorkflowDefinition definition,
        List<ResolvedApprover> resolvedObservers,
        bool isRejection,
        WorkflowStep? nextStep = null,
        List<ResolvedApprover>? nextStepApprovers = null);
}
