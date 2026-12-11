using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities;

public interface IEmployeeMirrorSyncActivity
{
    [Activity]
    Task SyncEmployeeCreatedAsync(EmployeeSyncEvent employee);

    [Activity]
    Task SyncEmployeeUpdatedAsync(EmployeeSyncEvent employee);

    [Activity]
    Task SyncEmployeeTerminatedAsync(EmployeeSyncEvent employee);
}
