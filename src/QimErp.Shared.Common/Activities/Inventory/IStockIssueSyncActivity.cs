using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Inventory;

public interface IStockIssueSyncActivity
{
    [Activity]
    Task ProcessAsync(StockIssueSyncRequest request, CancellationToken cancellationToken = default);
}
