namespace QimErp.Shared.Common.TenantSetup;

public static class BaseModel
{
    public static readonly string[] IncludedModuleKeys =
    [
        ModuleKeys.CoreHR,
        ModuleKeys.Leave,
        ModuleKeys.Reporting,
        ModuleKeys.Workflow,
    ];

    public static readonly string[] AppStoreItemKeys =
    [
        "core-hr",
        "leave",
        "reporting",
        "workflows",
    ];

    public static readonly string[] PlatformCapabilities =
    [
        "iam",
        "app-store",
        "platform",
        "reports",
    ];
}
