using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Gl;

[Workflow("GlReferenceDataSyncWorkflow")]
public interface IGlReferenceDataSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(GlReferenceDataSyncRequest request);
}
