using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.TenantReference;

public interface ITenantReferenceSyncActivity
{
    [Activity]
    Task ProcessAsync(TenantReferenceSyncRequest request, CancellationToken cancellationToken = default);
}
