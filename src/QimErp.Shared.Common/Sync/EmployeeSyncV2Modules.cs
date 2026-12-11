namespace QimErp.Shared.Common.Sync;

/// <summary>Modules migrated to EmployeeChangedEventV2 activity names (<c>SyncEmployeeCreatedV2:{Suffix}</c>, etc.); unlisted modules still receive V1 dual-publish.</summary>
public static class EmployeeSyncV2Modules
{
    private static readonly HashSet<string> Suffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Learning",
        "Performance",
        "Talent",
        "WorkforcePlanning",
        "Payroll",
        "TenantBilling",
        "Leave",
        "Benefit",
        "Surveys",
        "Recruitment",
        "EmployeeEngagement",
        "Project",
        "Inventory",
        "CashManagement",
        "Workflow"
    };

    public static bool UsesV2(string activitySuffix) =>
        !string.IsNullOrWhiteSpace(activitySuffix) && Suffixes.Contains(activitySuffix);
}
