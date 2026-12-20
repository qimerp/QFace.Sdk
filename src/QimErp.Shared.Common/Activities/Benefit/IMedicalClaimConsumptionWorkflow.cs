namespace QimErp.Shared.Common.Activities.Benefit;

public interface IMedicalClaimConsumptionWorkflow
{
    Task RunAsync(MedicalClaimConsumptionSyncRequest request);
}
