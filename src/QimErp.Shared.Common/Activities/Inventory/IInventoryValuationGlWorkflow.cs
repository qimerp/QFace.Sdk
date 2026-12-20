using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

[Workflow("InventoryValuationGlWorkflow")]
public interface IInventoryValuationGlWorkflow
{
    [WorkflowRun]
    Task RunAsync(InventoryValuationGlRequest request);
}
