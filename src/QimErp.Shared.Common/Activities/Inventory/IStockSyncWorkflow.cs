using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

[Workflow("StockSyncWorkflow")]
public interface IStockSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(StockSyncRequest request);
}
