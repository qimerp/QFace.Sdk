namespace QimErp.Shared.Common.Services.Workflow.Temporal;

public interface IModuleApprovalDispatcherActivity
{
    Task FinalizeApprovalAsync(ApprovalWorkflowInput input);

    Task AdvanceEntityStepAsync(
        ApprovalWorkflowInput input,
        WorkflowStep approvedStep,
        WorkflowStep nextStep,
        ApprovalSignal signal);

    Task RejectEntityAsync(
        ApprovalWorkflowInput input,
        WorkflowStep rejectedAtStep,
        ApprovalSignal signal);

    /// <summary>Timeout behaviour (auto-reject vs escalate) is module-specific.</summary>
    Task TimeoutEntityAsync(ApprovalWorkflowInput input, WorkflowStep timedOutStep);
}
