namespace QimErp.Shared.Common.Activities.Payroll;

public interface IDisciplinaryCaseSyncWorkflow
{
    Task RunAsync(DisciplinaryCaseSyncRequest request);
}
