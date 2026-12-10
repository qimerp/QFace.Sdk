using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities;

[Workflow("EmployeeBulkSyncWorkflow")]
public interface IEmployeeBulkSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(EmployeeBulkSyncRequest request);
}
