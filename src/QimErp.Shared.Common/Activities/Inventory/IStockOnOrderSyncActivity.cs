using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Inventory;

public interface IStockOnOrderSyncActivity
{
    [Activity]
    Task ProcessAsync(StockOnOrderSyncRequest request, CancellationToken cancellationToken = default);
}
