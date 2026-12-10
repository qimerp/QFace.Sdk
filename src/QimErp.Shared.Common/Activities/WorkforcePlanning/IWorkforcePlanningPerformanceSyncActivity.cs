using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.WorkforcePlanning;

public interface IWorkforcePlanningPerformanceSyncActivity
{
    [Activity]
    Task SyncAsync(WorkforcePlanningPerformanceSyncRequest request);
}
