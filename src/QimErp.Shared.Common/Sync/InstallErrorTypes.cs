namespace QimErp.Shared.Common.Sync;

/// <summary>Non-retryable Temporal failure types for App Store installs; Platform sets <see cref="NonRetryable"/> as NonRetryableErrorTypes.</summary>
public static class InstallErrorTypes
{
    public const string TenantMismatch = "Install.TenantMismatch";
    public const string UnknownAction = "Install.UnknownAction";
    public const string UnsupportedCountry = "Install.UnsupportedCountry";
    public const string PrerequisiteMissing = "Install.PrerequisiteMissing";
    public const string ModuleUnavailable = "Install.ModuleUnavailable";
    public const string GlNotSeeded = "Finance.GlNotSeeded";
    public const string InstallMissing = "AppStoreInstallMissing";
    public const string TenantScopeMismatch = "TenantScopeMismatch";

    public static readonly string[] NonRetryable =
    [
        TenantMismatch,
        UnknownAction,
        UnsupportedCountry,
        PrerequisiteMissing,
        ModuleUnavailable,
        GlNotSeeded,
        InstallMissing,
        TenantScopeMismatch,
    ];
}
