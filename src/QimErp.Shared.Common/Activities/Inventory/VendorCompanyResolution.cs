namespace QimErp.Shared.Common.Activities.Inventory;

public static class VendorCompanyResolver
{
    public const string ActivityName = "ResolveVendorCompanies";
    public const int MaxPageSize = 500;
}

/// <summary>Up to <see cref="VendorCompanyResolver.MaxPageSize"/> supplier ids. Has no CompanyId because one page spans companies and the activity interceptor would scope it to one.</summary>
public class VendorCompanyResolutionRequest
{
    public string TenantId { get; set; } = string.Empty;
    public List<Guid> VendorIds { get; set; } = [];
    public bool IncludeTotal { get; set; }
}

public class VendorCompanyResolutionResult
{
    /// <summary>A requested supplier that Finance does not hold is left out.</summary>
    public List<VendorCompanyResolution> Items { get; set; } = [];

    /// <summary>The tenant's suppliers that are not deleted; null unless <see cref="VendorCompanyResolutionRequest.IncludeTotal"/> is set.</summary>
    public int? ActiveTotal { get; set; }
}

public class VendorCompanyResolution
{
    public Guid VendorId { get; set; }

    /// <summary>Empty means Finance holds the supplier as shared by the whole tenant.</summary>
    public string CompanyId { get; set; } = string.Empty;

    public bool IsDeleted { get; set; }
}
