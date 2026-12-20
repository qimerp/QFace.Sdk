using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities;

[Workflow("AdminDataSyncWorkflow")]
public interface IAdminDataSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(AdminDataSyncRequest request);
}
