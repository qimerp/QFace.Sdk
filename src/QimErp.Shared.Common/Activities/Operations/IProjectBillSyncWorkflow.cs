using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Operations;

[Workflow("ProjectBillSyncWorkflow")]
public interface IProjectBillSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(ProjectBillSyncRequest request);
}
