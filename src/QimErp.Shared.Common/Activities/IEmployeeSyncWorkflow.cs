using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities;

[Workflow("EmployeeSyncWorkflow")]
public interface IEmployeeSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(EmployeeSyncRequest request);
}
