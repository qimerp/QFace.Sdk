using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

[Workflow("StockIssueSyncWorkflow")]
public interface IStockIssueSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(StockIssueSyncRequest request);
}
