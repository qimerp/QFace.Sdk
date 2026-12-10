#pragma warning disable CS0618 // Dual-publish bridge still references EmployeeChangedEvent
using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities;

/// <summary>A module with post-mirror setup (e.g. Leave) must call its idempotent Ensure* from both Created branches, for every bulk item, and from TenantSetupActivity.SyncEmployeeAsync.</summary>
public interface IEmployeeSyncActivity
{
    [Activity]
    Task SyncEmployeeCreatedAsync(EmployeeChangedEvent employee);

    [Activity]
    Task SyncEmployeeUpdatedAsync(EmployeeChangedEvent employee);

    [Activity]
    Task SyncEmployeeDeletedAsync(Guid employeeId, string tenantId, string employeeEmail, List<string>? selectedModules);

    [Activity]
    Task SyncEmployeeTerminatedAsync(EmployeeChangedEvent employeeChangedEvent);
}
