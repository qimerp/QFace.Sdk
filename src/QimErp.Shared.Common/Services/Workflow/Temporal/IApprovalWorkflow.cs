using Temporalio.Workflows;

namespace QimErp.Shared.Common.Services.Workflow.Temporal;

/// <summary>[Workflow]/[WorkflowRun] stay here; [WorkflowSignal]/[WorkflowQuery] must live only on the concrete ApprovalWorkflow or replay cannot invoke them.</summary>
[Workflow("ApprovalWorkflow")]
public interface IApprovalWorkflow
{
    [WorkflowRun]
    Task RunAsync(ApprovalWorkflowInput input);

    Task ApproveStepAsync(ApprovalSignal signal);

    Task RejectStepAsync(ApprovalSignal signal);

    Task ReturnStepAsync(ApprovalSignal signal);

    string GetCurrentState();
}
