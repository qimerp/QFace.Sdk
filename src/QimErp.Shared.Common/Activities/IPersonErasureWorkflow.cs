using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities;

[Workflow("PersonErasureWorkflow")]
public interface IPersonErasureWorkflow
{
    [WorkflowRun]
    Task RunAsync(PersonErasureRequest request);
}
