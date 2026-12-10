namespace QimErp.Shared.Common.Services.TenantSetup;

public interface ITenantModuleAccessService
{
    /// <summary>HTTP gating only: an unknown state reports false, which fails open for approvals; approvals must use <c>IWorkflowModuleApprovalGate.GetApprovalStateAsync</c>.</summary>
    Task<bool> IsModuleEnabledAsync(string? tenantId, string moduleKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>?> GetInstalledModuleKeysAsync(
        string? tenantId,
        CancellationToken cancellationToken = default);

    /// <summary>Override this: the default implementation cannot report <see cref="ModuleAccess.Unknown"/>.</summary>
    async Task<ModuleAccess> GetModuleAccessAsync(
        string? tenantId,
        string moduleKey,
        CancellationToken cancellationToken = default) =>
        await IsModuleEnabledAsync(tenantId, moduleKey, cancellationToken)
            ? ModuleAccess.Enabled
            : ModuleAccess.NotInstalled;
}
