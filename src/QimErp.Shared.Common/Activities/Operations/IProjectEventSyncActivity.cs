using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Operations;

public interface IProjectEventSyncActivity
{
    [Activity]
    Task ProcessAsync(ProjectEventSyncRequest request, CancellationToken cancellationToken = default);
}
