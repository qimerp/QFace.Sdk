using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Inventory;

public interface IInventoryValuationGlActivity
{
    [Activity]
    Task ProcessAsync(InventoryValuationGlRequest request, CancellationToken cancellationToken = default);
}
