using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Operations;

public interface IProjectBillSyncActivity
{
    [Activity]
    Task ProcessAsync(ProjectBillSyncRequest request, CancellationToken cancellationToken = default);
}
