namespace QimErp.Shared.Common.Sync;

/// <summary><c>SupportedCountryCodes</c> null means every country.</summary>
public sealed record ModuleSyncDefinition(
    string ItemKey,
    string ModuleKey,
    string[] SetupSteps,
    string? RequiresItemKey = null,
    string[]? PrerequisiteItemKeys = null,
    string? EmployeeBackfillStep = null,
    string? AdminDataBackfillStep = null,
    bool IsPlugin = false,
    string? DisableStep = null,
    string? SampleSeedStep = null,
    IReadOnlyList<string>? SupportedCountryCodes = null);

public sealed record SetupStepRoute(string StepName, string TaskQueue);
