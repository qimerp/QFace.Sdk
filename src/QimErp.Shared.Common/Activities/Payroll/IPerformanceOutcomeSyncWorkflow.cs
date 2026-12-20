namespace QimErp.Shared.Common.Activities.Payroll;

public interface IPerformanceOutcomeSyncWorkflow
{
    Task RunAsync(PerformanceOutcomeSyncRequest request);
}
