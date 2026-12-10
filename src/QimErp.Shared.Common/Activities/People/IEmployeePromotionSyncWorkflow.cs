namespace QimErp.Shared.Common.Activities.People;

public interface IEmployeePromotionSyncWorkflow
{
    Task RunAsync(EmployeePromotionSyncRequest request);
}
