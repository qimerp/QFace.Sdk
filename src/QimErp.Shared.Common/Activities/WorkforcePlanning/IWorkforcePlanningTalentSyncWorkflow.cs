namespace QimErp.Shared.Common.Activities.WorkforcePlanning;

public interface IWorkforcePlanningTalentSyncWorkflow
{
    Task RunAsync(WorkforcePlanningTalentSyncRequest request);
}
