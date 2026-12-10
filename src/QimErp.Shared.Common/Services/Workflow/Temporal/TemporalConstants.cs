namespace QimErp.Shared.Common.Services.Workflow.Temporal;

public static class TemporalConstants
{
    public const string TaskQueue = "qimerp-workflow-approvals";

    /// <summary>Temporal namespace — overridable via Temporal:Namespace config key.</summary>
    public const string DefaultNamespace = "qimerp";

    /// <summary>Always served by the CoreHR Employee worker.</summary>
    public const string ApproverResolverTaskQueue = "qimerp-employee-approvals";

    /// <summary>module must match the ApprovalWorkflowInput.Module used by that module's entities.</summary>
    public static string ModuleTaskQueue(string module) =>
        module.ToLowerInvariant() switch
        {
            "hr" => ApproverResolverTaskQueue,
            _ => $"qimerp-{module.ToLowerInvariant()}-approvals"
        };

    /// <summary>Appends suffix (e.g. "-local") unless already present.</summary>
    public static string ApplyTaskQueueSuffix(string baseQueue, string suffix)
    {
        if (string.IsNullOrEmpty(suffix))
            return baseQueue;

        return baseQueue.EndsWith(suffix, StringComparison.Ordinal)
            ? baseQueue
            : baseQueue + suffix;
    }

    public static string ExtractTaskQueueSuffix(string resolvedQueue, string baseQueue)
    {
        if (resolvedQueue.StartsWith(baseQueue, StringComparison.Ordinal)
            && resolvedQueue.Length > baseQueue.Length)
        {
            return resolvedQueue[baseQueue.Length..];
        }

        return string.Empty;
    }

    /// <summary>Changing this format invalidates every in-flight workflow handle; coordinate with a rolling deploy.</summary>
    public static string WorkflowId(string entityType, string entityId) =>
        $"approval-{entityType}-{entityId}";
}
