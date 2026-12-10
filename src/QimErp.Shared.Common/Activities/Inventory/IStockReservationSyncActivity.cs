using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Inventory;

public interface IStockReservationSyncActivity
{
    [Activity]
    Task ProcessAsync(StockReservationSyncRequest request, CancellationToken cancellationToken = default);
}
