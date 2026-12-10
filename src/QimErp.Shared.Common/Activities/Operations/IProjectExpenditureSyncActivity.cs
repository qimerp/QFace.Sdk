using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Operations;

public interface IProjectExpenditureSyncActivity
{
    [Activity]
    Task ProcessAsync(ProjectExpenditureSyncRequest request, CancellationToken cancellationToken = default);
}
