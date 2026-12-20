namespace QimErp.Shared.Common.Activities.WorkforcePlanning;

public interface IWorkforcePlanningPerformanceSyncWorkflow
{
    Task RunAsync(WorkforcePlanningPerformanceSyncRequest request);
}
