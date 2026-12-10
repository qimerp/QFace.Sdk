namespace QimErp.Shared.Common.Activities.Payroll;

public interface ILearningSyncWorkflow
{
    Task RunAsync(LearningSyncRequest request);
}
