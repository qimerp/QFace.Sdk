using QimErp.Shared.Common.Contracts;

namespace QimErp.Shared.Common.Services.Employees;

/// <summary>Calls <c>GET /internal/employees/{id}/sync-projection</c> with <c>X-Internal-Api-Key</c>.</summary>
public interface IEmployeeSyncProjectionClient
{
    Task<EmployeeSyncProjection?> GetAsync(Guid employeeId, CancellationToken cancellationToken = default);

    Task<EmployeeSyncProjection?> GetAsync(Guid employeeId, bool includeStatutory, CancellationToken cancellationToken = default);

    Task<string?> GetDeletionEmailAsync(Guid employeeId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Employee deletion identity lookup is not implemented.");
}
