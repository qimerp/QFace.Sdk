using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Payroll;

[Workflow("LeaveSyncWorkflow")]
public interface ILeaveSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(LeaveSyncRequest request);
}
