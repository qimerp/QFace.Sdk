using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Inventory;

public interface ICustomerSyncActivity
{
    [Activity]
    Task ProcessAsync(CustomerSyncRequest request, CancellationToken cancellationToken = default);
}
