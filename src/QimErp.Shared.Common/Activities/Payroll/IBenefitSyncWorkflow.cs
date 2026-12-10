namespace QimErp.Shared.Common.Activities.Payroll;

public interface IBenefitSyncWorkflow
{
    Task RunAsync(BenefitSyncRequest request);
}
