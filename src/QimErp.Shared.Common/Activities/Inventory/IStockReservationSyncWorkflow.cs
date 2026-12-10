using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

[Workflow("StockReservationSyncWorkflow")]
public interface IStockReservationSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(StockReservationSyncRequest request);
}
