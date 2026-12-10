using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.WorkforcePlanning;

public interface IWorkforcePlanningTalentSyncActivity
{
    [Activity]
    Task SyncAsync(WorkforcePlanningTalentSyncRequest request);
}
