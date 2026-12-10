namespace QimErp.Shared.Common.Contracts;

public sealed record TenantBrandingRecord(
    string TenantId,
    string CompanyName,
    string? CompanyEmail,
    string? LogoUrl,
    string? Country,
    string? Phone,
    string? BaseCurrency = null,
    string? CurrencySymbol = null,
    string? DateFormat = null,
    string? WorkingDays = null
);
