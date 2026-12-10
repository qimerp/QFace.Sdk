using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities;

/// <summary>Implementers fetch <see cref="Contracts.EmployeeSyncProjection"/> at activity time. The bulk <c>SyncEmployeesCreatedBulkV2:{Suffix}</c> activity is registered on the concrete class, not declared here.</summary>
public interface IEmployeeSyncActivityV2
{
    [Activity]
    Task SyncEmployeeCreatedV2Async(EmployeeChangedEventV2 employee);

    [Activity]
    Task SyncEmployeeUpdatedV2Async(EmployeeChangedEventV2 employee);

    [Activity]
    Task SyncEmployeeTerminatedV2Async(EmployeeChangedEventV2 employee);
}
