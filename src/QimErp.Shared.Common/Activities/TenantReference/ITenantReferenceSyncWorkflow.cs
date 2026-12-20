using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.TenantReference;

[Workflow("TenantReferenceSyncWorkflow")]
public interface ITenantReferenceSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(TenantReferenceSyncRequest request);
}
