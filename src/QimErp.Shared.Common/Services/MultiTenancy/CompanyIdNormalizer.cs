namespace QimErp.Shared.Common.Services.MultiTenancy;

/// <summary>Normalise every company id: Guid casing can differ, but PostgreSQL string equality is case-sensitive and breaks EF global filters.</summary>
public static class CompanyIdNormalizer
{
    public static string Normalize(string? companyId)
    {
        return NormalizeOrNull(companyId) ?? string.Empty;
    }

    public static string? NormalizeOrNull(string? companyId)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            return null;

        return Guid.TryParse(companyId.Trim(), out var g) ? g.ToString("D") : companyId.Trim();
    }
}
