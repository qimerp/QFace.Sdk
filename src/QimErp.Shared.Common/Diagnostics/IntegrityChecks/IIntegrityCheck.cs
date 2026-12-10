namespace QimErp.Shared.Common.Diagnostics.IntegrityChecks;

public interface IIntegrityCheck
{
    /// <summary>Stable identifier used in logs and metrics, e.g. "leave.request.employee_orphan".</summary>
    string Name { get; }

    Task<IntegrityCheckResult> RunAsync(CancellationToken cancellationToken);
}
