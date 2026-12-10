namespace QimErp.Shared.Common.TenantSetup;

public sealed record StatutoryPensionConfig(
    string PensionAuthorityName,
    decimal EmployeeRateTier1, decimal EmployerRateTier1,
    decimal EmployeeRateTier2, decimal EmployerRateTier2,
    decimal EmployeeRateTier3, decimal EmployerRateTier3,
    string Tier1Code, string Tier2Code, string Tier3Code,
    string Tier1TrusteeName, string Tier2TrusteeName,
    decimal? AnnualContributionCeiling);

/// <summary><see cref="SlabWidth"/> = 0 on the last band means remainder / unlimited.</summary>
public sealed record TaxBracketDefinition(
    decimal SlabWidth,
    decimal Rate);

public sealed record PayrollSettingsDefaults(
    string Currency, string CurrencySymbol,
    int DefaultWorkingDaysPerWeek, int DefaultWorkingHoursPerDay,
    bool IsMonthly, string TaxAuthorityName);

public sealed record LeaveTypeDefinition(
    string Name, string Code, int EntitlementDays,
    bool WomenOnly, string Icon, string Category,
    bool IsEarned, bool CarryOverAllowed, int? CarryOverDays,
    int? MaxConsecutiveDays, int? MinAdvanceNoticeDays, int? MaxPerRequest,
    string Description, string Rules, string Eligibility,
    string Documentation, string ApprovalProcess,
    bool MenOnly = false, bool Unpaid = false);

public sealed record PublicHolidayDefinition(
    string Name, int Month, int Day, bool IsFixed,
    string? Note = null);

/// <summary><see cref="CalculationType"/> is "Fixed", "Percentage" or "PerUnit".</summary>
public sealed record AllowanceDefinition(
    string Code,
    string Name,
    string CalculationType,
    decimal? DefaultAmount,
    bool IsTaxable,
    string? Description,
    string? ExpenseAccountCode,
    string? ExpenseAccountName,
    string? IconName,
    string? IconBackground,
    string? IconForeground);

/// <summary>Never include PAYE: it is seeded via <see cref="ICountrySetupProfile.GetIncomeTaxBrackets"/>.</summary>
public sealed record DeductionDefinition(
    string Code,
    string Name,
    string CalculationType,
    decimal? DefaultAmount,
    bool IsStatutory,
    bool IsTaxable,
    string? Description,
    string? PayableAccountCode,
    string? PayableAccountName,
    string? IconName,
    string? IconBackground,
    string? IconForeground);

public sealed record GradeDefinition(
    string Code,
    string Name,
    int Level,
    decimal MinSalary,
    decimal MaxSalary,
    string? Description);

public sealed record BankSeedDefinition(
    string Code,
    string Name,
    string ShortName,
    string Category,
    string Phone,
    string? Website,
    string? Email,
    string HeadOfficeAddress,
    int DisplayOrder);

public sealed record DocumentTypeDefinition(
    string Code,
    string Name,
    int DisplayOrder);
