using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Inventory;

public interface IVendorSyncActivity
{
    [Activity]
    Task ProcessAsync(VendorSyncRequest request, CancellationToken cancellationToken = default);
}
