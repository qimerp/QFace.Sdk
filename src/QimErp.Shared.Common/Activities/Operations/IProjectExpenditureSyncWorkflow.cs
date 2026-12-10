using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Operations;

[Workflow("ProjectExpenditureSyncWorkflow")]
public interface IProjectExpenditureSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(ProjectExpenditureSyncRequest request);
}
