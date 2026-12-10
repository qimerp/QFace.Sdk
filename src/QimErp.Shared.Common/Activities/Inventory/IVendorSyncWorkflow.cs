using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

[Workflow("VendorSyncWorkflow")]
public interface IVendorSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(VendorSyncRequest request);
}
