namespace QFace.Sdk.Temporal.Helpers;

public static class TemporalNaming
{
    /// <summary>Format "{category}-{entityType}-{entityId}".</summary>
    public static string WorkflowId(string category, string entityType, string entityId)
        => $"{category.ToLowerInvariant()}-{entityType}-{entityId}";

    /// <summary>Format "{category}-{tenantId}-{entityType}-{entityId}" for tenant-isolated Temporal workflows.</summary>
    public static string WorkflowId(string category, string tenantId, string entityType, string entityId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);
        return $"{category.Trim().ToLowerInvariant()}-{tenantId.Trim()}-{entityType.Trim()}-{entityId.Trim()}";
    }

    /// <summary>Format "{prefix}-{module}".</summary>
    public static string TaskQueue(string prefix, string module)
        => $"{prefix.ToLowerInvariant()}-{module.ToLowerInvariant()}";

    public static string ExtractHost(string address)
    {
        if (string.IsNullOrWhiteSpace(address)) return address;
        var colonIndex = address.LastIndexOf(':');
        return colonIndex > 0 ? address[..colonIndex] : address;
    }

    public static bool IsLocalAddress(string address)
    {
        var host = ExtractHost(address).ToLowerInvariant();
        return host is "localhost" or "127.0.0.1" or "::1" or "0.0.0.0";
    }

    /// <summary>Appends the suffix of currentQueue (relative to currentQueueBase) to baseQueue; the workflow-side equivalent of TemporalOptions.WithTaskQueueSuffix.</summary>
    public static string SuffixedFromCurrentQueue(string baseQueue, string currentQueue, string currentQueueBase)
    {
        if (string.IsNullOrEmpty(currentQueue) || string.IsNullOrEmpty(currentQueueBase))
            return baseQueue;
        if (!currentQueue.StartsWith(currentQueueBase, StringComparison.Ordinal))
            return baseQueue;
        var suffix = currentQueue[currentQueueBase.Length..];
        return string.IsNullOrEmpty(suffix) ? baseQueue : baseQueue + suffix;
    }
}
