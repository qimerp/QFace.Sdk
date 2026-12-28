namespace QimErp.Shared.Common.Entities;

/// <summary>
/// Marker interface for catalog, lookup, and configuration entities that default to tenant-shared
/// (<c>CompanyId = ""</c>) across all companies in a tenant while still allowing optional company-specific
/// rows (<c>CompanyId = &lt;companyId&gt;</c>) when explicitly assigned.
/// Unlike <see cref="ITenantWideEntity"/> (which disables <c>CompanyId</c> query filtering entirely),
/// an <see cref="ISharedCatalogEntity"/> still participates in tenant/company query filtering
/// (<c>CompanyId == ""</c> is visible to all companies; <c>CompanyId == X</c> is visible only to company <c>X</c>),
/// is never auto-stamped with the active company on creation unless explicitly requested,
/// and is never overwritten by <c>CompanyStampActivities</c>.
/// </summary>
public interface ISharedCatalogEntity
{
}
