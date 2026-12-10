using QimErp.Shared.Common.Services.MultiTenancy;

namespace QimErp.Shared.Common.Extensions;

/// <summary>Must be implemented by the DbContext, not a service; CurrentTenantId is never null and returns NoTenantSentinel when no tenant is in scope.</summary>
public interface ITenantQueryFilterContext
{
    string CurrentTenantId { get; }
}

/// <summary>Must be implemented by the DbContext; AllowedCompanyIds must contain "" whenever CompanyFilterActive.</summary>
public interface ICompanyQueryFilterContext
{
    bool CompanyFilterActive { get; }
    string[] AllowedCompanyIds { get; }
}

public interface IScopedQueryFilterContext : ITenantQueryFilterContext, ICompanyQueryFilterContext
{
}

public static class ModelBuilderExtensions
{
    /// <summary>Tenant key used when no tenant is in scope; it never matches a real TenantId, so the filter fails closed.</summary>
    public const string NoTenantSentinel = " ::no-tenant::";

    [Obsolete("Filters are applied by TenantCompanyQueryFilterConvention; this call is redundant.")]
    public static void ApplyGlobalFilters(this ModelBuilder modelBuilder, ITenantQueryFilterContext context)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(AuditableEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            if (entityType.IsOwned() || entityType.BaseType is not null || entityType.FindPrimaryKey() is null)
                continue;

            typeof(ModelBuilderExtensions)
                .GetMethod(nameof(ApplyGlobalFilter), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(entityType.ClrType)
                .Invoke(null, [modelBuilder, context]);
        }
    }

    private static void ApplyGlobalFilter<TEntity>(
        ModelBuilder modelBuilder,
        ITenantQueryFilterContext context)
        where TEntity : AuditableEntity
    {
        // Read through the DbContext-rooted `context`, never the injected ITenantContext: a service closure bakes the tenant into the cached query plan.
        modelBuilder.Entity<TEntity>().HasQueryFilter(e =>
            e.DataStatus != DataState.Deleted &&
            (e.IsGlobal || e.TenantId == context.CurrentTenantId)
        );
    }
}
