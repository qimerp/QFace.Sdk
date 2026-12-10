using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Inventory;

public interface IStockSyncActivity
{
    [Activity]
    Task ProcessAsync(StockSyncRequest request, CancellationToken cancellationToken = default);
}
