using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Operations;

[Workflow("ProjectEventSyncWorkflow")]
public interface IProjectEventSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(ProjectEventSyncRequest request);
}
