using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Payroll;

[Workflow("LeaveEncashmentWorkflow")]
public interface ILeaveEncashmentWorkflow
{
    [WorkflowRun]
    Task RunAsync(LeaveEncashmentRequest request);
}
