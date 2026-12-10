namespace QimErp.Shared.Common.Sync;

/// <summary>
/// Temporal activity names and queue for CoreHR employee install backfill.
/// </summary>
public static class EmployeeInstallBackfill
{
    public const string TaskQueue = "qimerp-corehr-employee-tenant-setup";
    public const string LoadBatchActivity = "LoadEmployeeBackfillBatch";
    public const string CountActivity = "CountEmployeesForBackfill";
    public const string CountActivityV3 = "CountEmployeesForBackfillV3";
    public const string LoadPageActivityV3 = "LoadEmployeeBackfillBatchV3";
}

/// <summary>A bare string arg has no TenantId property for TenantContextActivityInterceptor to find — wrap it.</summary>
public sealed class EmployeeBackfillCountRequest
{
    public required string TenantId { get; set; }
}

/// <summary>A bare string arg has no TenantId property for TenantContextActivityInterceptor to find — wrap it.</summary>
public sealed class EmployeeBackfillBatchRequest
{
    public required string TenantId { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<string>? SelectedModules { get; set; }
}

/// <summary>Keyset page request; <see cref="CountActivityV3"/> ignores <see cref="AfterId"/> and <see cref="PageSize"/>.</summary>
public sealed class EmployeeBackfillPageRequest
{
    public string TenantId { get; set; } = string.Empty;
    public Guid? AfterId { get; set; }
    public int PageSize { get; set; } = 200;
    public DateTime? ModifiedSince { get; set; }
    public bool IncludeInactive { get; set; }
    public List<string> SelectedModules { get; set; } = [];
}

public sealed class EmployeeBackfillPage
{
    public List<EmployeeChangedEventV2> Items { get; set; } = [];

    /// <summary>Null on the last page.</summary>
    public Guid? NextAfterId { get; set; }
}
