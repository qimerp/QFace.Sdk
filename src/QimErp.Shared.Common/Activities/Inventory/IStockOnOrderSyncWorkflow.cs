using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

[Workflow("StockOnOrderSyncWorkflow")]
public interface IStockOnOrderSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(StockOnOrderSyncRequest request);
}
