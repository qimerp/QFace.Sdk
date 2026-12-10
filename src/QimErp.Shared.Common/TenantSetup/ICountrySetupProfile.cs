namespace QimErp.Shared.Common.TenantSetup;

public interface ICountrySetupProfile
{
    bool SupportsOperationalSetup => false;

    string CountryCode { get; }           // ISO 3166-1 alpha-2: "GH", "NG", "KE"
    string CountryName { get; }
    string Currency { get; }              // "GHS", "NGN", "KES"
    string CurrencySymbol { get; }        // "₵", "₦", "KSh"

    StatutoryPensionConfig GetPensionConfig();
    IReadOnlyList<TaxBracketDefinition> GetIncomeTaxBrackets();
    PayrollSettingsDefaults GetPayrollDefaults();
    IReadOnlyList<LeaveTypeDefinition> GetLeaveTypes();
    IReadOnlyList<PublicHolidayDefinition> GetPublicHolidays(int year);

    IReadOnlyList<AllowanceDefinition> GetAllowances();

    // Must not include PAYE; it is seeded separately via TaxConfiguration.
    IReadOnlyList<DeductionDefinition> GetDeductions();

    IReadOnlyList<GradeDefinition> GetGrades();

    IReadOnlyList<BankSeedDefinition> GetBanks();

    /// <summary>Passport is expected in every country's list.</summary>
    IReadOnlyList<DocumentTypeDefinition> GetDocumentTypes();

    // tier: 1 = basic/mandatory, 2 = occupational/supplementary, 3 = voluntary.
    string GetPensionLedgerCode(int tier);

    string GetPensionLedgerName(int tier);
}
