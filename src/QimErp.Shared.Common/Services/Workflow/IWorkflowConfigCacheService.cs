namespace QimErp.Shared.Common.Services.Workflow;

public interface IWorkflowConfigCacheService
{
    [Obsolete(WorkflowConfigCacheObsolete.Message)]
    Task<EntityWorkflowConfig?> GetEntityConfigAsync(string module, string entityType, string? tenantId = null);

    [Obsolete(WorkflowConfigCacheObsolete.Message)]
    Task<bool> IsWorkflowEnabledAsync(string module, string entityType, string operation, string? tenantId = null);

    [Obsolete(WorkflowConfigCacheObsolete.Message)]
    Task<string?> GetWorkflowCodeAsync(string module, string entityType, string operation, string? tenantId = null);

    [Obsolete(WorkflowConfigCacheObsolete.Message)]
    Task<List<WorkflowTriggerCondition>> GetTriggerConditionsAsync(
        string module,
        string entityType,
        string operation,
        string? tenantId = null);

    /// <summary>Override this: the default implementation cannot report <see cref="WorkflowConfigLookupStatus.Unknown"/>.</summary>
    async Task<WorkflowConfigLookup> LookupEntityConfigAsync(string module, string entityType, string? tenantId = null)
    {
#pragma warning disable CS0618
        var config = await GetEntityConfigAsync(module, entityType, tenantId);
#pragma warning restore CS0618
        return config is null ? WorkflowConfigLookup.Absent : WorkflowConfigLookup.Found(config);
    }

    /// <summary>Override this: the default reports Unknown, which refuses writes, because a missing key without the warm marker is not proof nothing is bound.</summary>
    Task<WorkflowCacheWarmStatus> GetTenantWarmStatusAsync(string module, string entityType, string? tenantId = null) =>
        Task.FromResult(WorkflowCacheWarmStatus.Unknown);
}

public static class WorkflowConfigCacheObsolete
{
    public const string Message =
        "Not safe for approval decisions: a read failure reads as 'no approval'. " +
        "Use IWorkflowModuleApprovalGate.GetApprovalStateAsync / LookupEntityConfigAsync.";
}
