namespace QimErp.Shared.Common.Sync;

public static class BulkSyncReasons
{
    public const string NotInScope = "NotInScope";
    public const string StaleVersion = "StaleVersion";
    public const string NotApplicable = "NotApplicable";
    public const string TenantMismatch = "TenantMismatch";
    public const string IdentityConflict = "IdentityConflict";
    public const string ProjectionMissing = "ProjectionMissing";
    public const string Validation = "Validation";
    public const string UnknownAction = "UnknownAction";
    public const string UnsupportedCountry = "UnsupportedCountry";
    public const string StatutoryAccessDenied = "StatutoryAccessDenied";
    public const string Transient = "Transient";
    public const string Unexpected = "Unexpected";

    private static readonly HashSet<string> Known = new(StringComparer.Ordinal)
    {
        NotInScope,
        StaleVersion,
        NotApplicable,
        TenantMismatch,
        IdentityConflict,
        ProjectionMissing,
        Validation,
        UnknownAction,
        UnsupportedCountry,
        StatutoryAccessDenied,
        Transient,
        Unexpected,
    };

    public static bool IsKnown(string? reason) => reason is not null && Known.Contains(reason);

    public static bool IsExpectedSkip(string reason) =>
        string.Equals(reason, StaleVersion, StringComparison.Ordinal)
        || string.Equals(reason, NotApplicable, StringComparison.Ordinal);
}
