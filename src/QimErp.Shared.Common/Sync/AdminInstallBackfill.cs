using QimErp.Shared.Common.Activities;

namespace QimErp.Shared.Common.Sync;

/// <summary>Temporal activity names and queue for CoreHR admin reference install backfill.</summary>
public static class AdminInstallBackfill
{
    public const string TaskQueue = EmployeeInstallBackfill.TaskQueue;
    public const string CountsActivityV2 = "GetAdminBackfillCountsV2";
    public const string LoadPageActivityV2 = "LoadAdminBackfillBatchV2";
}

/// <summary>Active admin entity counts in CoreHR for one tenant.</summary>
public sealed class AdminBackfillCounts
{
    public int JobTitles { get; set; }
    public int JobStatuses { get; set; }
    public int OrganizationalUnits { get; set; }
    public int Stations { get; set; }
    public int Ranks { get; set; }

    public int Total => JobTitles + JobStatuses + OrganizationalUnits + Stations + Ranks;
}

/// <summary>Keyset page request; <see cref="AdminInstallBackfill.CountsActivityV2"/> ignores <see cref="EntityType"/>, <see cref="AfterId"/> and <see cref="PageSize"/>.</summary>
public sealed class AdminBackfillPageRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public Guid? AfterId { get; set; }
    public int PageSize { get; set; } = 200;
    public DateTime? ModifiedSince { get; set; }
    public bool IncludeInactive { get; set; }
    public List<string> SelectedModules { get; set; } = [];
}

public sealed class AdminBackfillPage
{
    public List<AdminDataSyncRequest> Items { get; set; } = [];

    /// <summary>Null on the last page.</summary>
    public Guid? NextAfterId { get; set; }
}

/// <summary>A bare string arg has no TenantId property for TenantContextActivityInterceptor to find — wrap it.</summary>
public sealed class AdminBackfillBatchRequest
{
    public required string TenantId { get; set; }
    public required string EntityType { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<string>? SelectedModules { get; set; }
}
