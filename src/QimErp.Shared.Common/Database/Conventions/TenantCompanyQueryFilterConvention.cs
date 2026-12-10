using QimErp.Shared.Common.AppSettings.Authorization;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace QimErp.Shared.Common.Database.Conventions;

/// <summary>
/// Applies the tenant + company global query filter at <c>ModelFinalizing</c>, i.e. after every module
/// has run <c>ApplyConfigurationsFromAssembly</c>, so entity types reachable only through an
/// <see cref="IEntityTypeConfiguration{TEntity}"/> (no <c>DbSet&lt;&gt;</c>) are filtered too.
/// </summary>
public sealed class TenantCompanyQueryFilterConvention(IScopedQueryFilterContext context)
    : IModelFinalizingConvention
{
    private static readonly MethodInfo FullFilterBuilder =
        typeof(TenantCompanyQueryFilterConvention).GetMethod(nameof(BuildFullFilter), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo TenantFilterBuilder =
        typeof(TenantCompanyQueryFilterConvention).GetMethod(nameof(BuildTenantFilter), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo CompanyClauseBuilder =
        typeof(TenantCompanyQueryFilterConvention).GetMethod(nameof(BuildCompanyClause), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo EmployeeFilterBuilder =
        typeof(TenantCompanyQueryFilterConvention).GetMethod(nameof(BuildEmployeeFilter), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo TenantClauseBuilder =
        typeof(TenantCompanyQueryFilterConvention).GetMethod(nameof(BuildTenantClause), BindingFlags.NonPublic | BindingFlags.Static)!;

    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> conventionContext)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            if (!typeof(AuditableEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            if (entityType.IsOwned() || entityType.FindPrimaryKey() is null)
                continue;

            if (entityType.BaseType is not null)
            {
                GuardTenantOwnedMarkerIsOnRoot(entityType);
                continue;
            }

            var existing = entityType.GetQueryFilter();
            var filter = BuildFilter(entityType, existing);

            if (typeof(ITenantOwnedEntity).IsAssignableFrom(entityType.ClrType))
                filter = RequireCurrentTenant(entityType, filter);

            if (!ReferenceEquals(filter, existing))
                SetFilter(entityType, filter);
        }
    }

    private LambdaExpression BuildFilter(IConventionEntityType entityType, LambdaExpression? existing)
    {
        if (entityType.ClrType == typeof(AppSetting) && context is IAppSettingMetadataQueryContext metadata)
        {
            var metadataFilter = BuildAppSettingFilter(metadata);
            if (existing is not null)
            {
                var metadataParameter = metadataFilter.Parameters[0];
                var priorBody = new ParameterRebinder(existing.Parameters[0], metadataParameter).Visit(existing.Body)!;
                metadataFilter = Expression.Lambda(Expression.AndAlso(metadataFilter.Body, priorBody), metadataParameter);
            }
            return metadataFilter;
        }

        var tenantWide = typeof(ITenantWideEntity).IsAssignableFrom(entityType.ClrType);

        if (existing is null)
        {
            var builder = tenantWide
                ? TenantFilterBuilder
                : typeof(EmployeeBase).IsAssignableFrom(entityType.ClrType)
                    ? EmployeeFilterBuilder
                    : FullFilterBuilder;
            return (LambdaExpression)builder.MakeGenericMethod(entityType.ClrType).Invoke(null, [context])!;
        }

        if (!ReferencesTenant(existing, entityType.ClrType))
            throw new InvalidOperationException(
                $"The query filter on {entityType.ClrType.Name} replaces the tenant filter but never compares a TenantId to the current tenant.");

        // A filter that already references CompanyId owns its own company scoping — do not AND the generic clause on.
        if (tenantWide || ReferencesCompanyId(existing))
            return existing;

        // The 17 Accounting configurations replace the global filter outright; without this AND,
        // Bills, Vendors, Journals, Fixed Assets and MoMo keep no company scoping at all.
        var clause = (LambdaExpression)CompanyClauseBuilder
            .MakeGenericMethod(entityType.ClrType)
            .Invoke(null, [context])!;

        return AndAlso(existing, clause);
    }

    /// <summary>
    /// Only ever narrows: a top-level conjunct <c>IsGlobal || X</c> becomes <c>X</c>, and
    /// <c>TenantId == CurrentTenantId</c> is ANDed on when no top-level conjunct already says so.
    /// </summary>
    private LambdaExpression RequireCurrentTenant(IConventionEntityType entityType, LambdaExpression filter)
    {
        var parameter = filter.Parameters[0];
        var body = DropGlobalArmFromConjuncts(filter.Body, parameter);
        var narrowed = Expression.Lambda(body, parameter);

        if (HasCurrentTenantConjunct(body, parameter))
            return narrowed;

        var tenantClause = (LambdaExpression)TenantClauseBuilder
            .MakeGenericMethod(entityType.ClrType)
            .Invoke(null, [context])!;

        return AndAlso(narrowed, tenantClause);
    }

    private static Expression DropGlobalArmFromConjuncts(Expression node, ParameterExpression parameter)
    {
        if (node.NodeType == ExpressionType.AndAlso)
        {
            var and = (BinaryExpression)node;
            var left = DropGlobalArmFromConjuncts(and.Left, parameter);
            var right = DropGlobalArmFromConjuncts(and.Right, parameter);
            return left == and.Left && right == and.Right ? and : Expression.AndAlso(left, right);
        }

        if (node.NodeType == ExpressionType.OrElse)
        {
            var or = (BinaryExpression)node;
            if (IsGlobalFlag(or.Left, parameter))
                return or.Right;
            if (IsGlobalFlag(or.Right, parameter))
                return or.Left;
        }

        return node;
    }

    private static bool IsGlobalFlag(Expression node, ParameterExpression parameter) =>
        node is MemberExpression { Member.Name: nameof(AuditableEntity.IsGlobal) } member
        && member.Expression == parameter;

    private bool HasCurrentTenantConjunct(Expression node, ParameterExpression parameter)
    {
        if (node.NodeType == ExpressionType.AndAlso)
        {
            var and = (BinaryExpression)node;
            return HasCurrentTenantConjunct(and.Left, parameter) || HasCurrentTenantConjunct(and.Right, parameter);
        }

        return node is BinaryExpression { NodeType: ExpressionType.Equal } equal
               && equal.Left is MemberExpression { Member.Name: nameof(AuditableEntity.TenantId) } tenant
               && tenant.Expression == parameter
               && equal.Right is MemberExpression { Member.Name: nameof(ITenantQueryFilterContext.CurrentTenantId) } current
               && current.Member.DeclaringType == typeof(ITenantQueryFilterContext)
               && IsThisDbContext(current.Expression);
    }

    private bool IsThisDbContext(Expression? instance)
    {
        var value = instance switch
        {
            ConstantExpression constant => constant.Value,
            MemberExpression { Expression: ConstantExpression closure, Member: FieldInfo field } => field.GetValue(closure.Value),
            _ => null,
        };

        return value is not null && ReferenceEquals(value, context);
    }

    private static void GuardTenantOwnedMarkerIsOnRoot(IConventionEntityType entityType)
    {
        var root = entityType.GetRootType();
        if (typeof(ITenantOwnedEntity).IsAssignableFrom(entityType.ClrType)
            && !typeof(ITenantOwnedEntity).IsAssignableFrom(root.ClrType))
        {
            throw new InvalidOperationException(
                $"{entityType.ClrType.Name} implements {nameof(ITenantOwnedEntity)} but its root entity type " +
                $"{root.ClrType.Name} does not; the query filter lives on the root, so declare the marker there.");
        }
    }

    private static LambdaExpression AndAlso(LambdaExpression left, LambdaExpression right)
    {
        var parameter = left.Parameters[0];
        var rightBody = new ParameterRebinder(right.Parameters[0], parameter).Visit(right.Body)!;
        return Expression.Lambda(Expression.AndAlso(left.Body, rightBody), parameter);
    }

    // Conventions cannot overwrite an Explicit HasQueryFilter; the mutable metadata API can.
    private static void SetFilter(IConventionEntityType entityType, LambdaExpression filter)
    {
        ((IMutableEntityType)entityType).SetQueryFilter(filter);
    }

    private static bool ReferencesTenant(LambdaExpression filter, Type entityClrType)
    {
        var detector = new TenantIdDetector(entityClrType);
        detector.Visit(filter.Body);
        return detector.Found;
    }

    private static bool ReferencesCompanyId(LambdaExpression filter)
    {
        var detector = new CompanyIdDetector();
        detector.Visit(filter.Body);
        return detector.Found;
    }

    /// <remarks>
    /// <paramref name="ctx"/> is the DbContext instance. Member access rooted on the context is
    /// re-evaluated per query as an <c>@__ef_filter__</c> parameter; closing over a service instead
    /// makes EF funcletize the value into a baked-in SQL constant shared across tenants.
    /// </remarks>
    private static LambdaExpression BuildFullFilter<TEntity>(IScopedQueryFilterContext ctx)
        where TEntity : AuditableEntity
    {
        Expression<Func<TEntity, bool>> filter = e =>
            e.DataStatus != DataState.Deleted
            && (e.IsGlobal || e.TenantId == ctx.CurrentTenantId)
            && (ctx.CompanyFilterActive == false || ctx.AllowedCompanyIds.Contains(e.CompanyId));

        return filter;
    }

    private static LambdaExpression BuildAppSettingFilter(IAppSettingMetadataQueryContext ctx)
    {
        Expression<Func<AppSetting, bool>> filter = e =>
            e.DataStatus != DataState.Deleted
            && (e.IsGlobal || e.TenantId == ctx.CurrentTenantId)
            && (!ctx.CompanyFilterActive || ctx.AllowedCompanyIds.Contains(e.CompanyId)
                || (e.TenantId == ctx.MetadataTenantId
                    && ctx.MetadataTenantId == ctx.CurrentTenantId
                    && e.Category == ctx.MetadataCategory && ctx.MetadataKeys.Contains(e.Key)
                    && (ctx.MetadataReadAllCompanies || ctx.MetadataReadCompanyIds.Contains(e.CompanyId))));
        return filter;
    }

    private static LambdaExpression BuildEmployeeFilter<TEntity>(IScopedQueryFilterContext ctx)
        where TEntity : EmployeeBase
    {
        Expression<Func<TEntity, bool>> filter = e =>
            e.DataStatus != DataState.Deleted
            && (e.IsGlobal || e.TenantId == ctx.CurrentTenantId)
            && (ctx.CompanyFilterActive == false
                || e.IsVisibleAcrossCompanies
                || ctx.AllowedCompanyIds.Contains(e.CompanyId));

        return filter;
    }

    private static LambdaExpression BuildTenantFilter<TEntity>(IScopedQueryFilterContext ctx)
        where TEntity : AuditableEntity
    {
        Expression<Func<TEntity, bool>> filter = e =>
            e.DataStatus != DataState.Deleted
            && (e.IsGlobal || e.TenantId == ctx.CurrentTenantId);

        return filter;
    }

    private static LambdaExpression BuildCompanyClause<TEntity>(IScopedQueryFilterContext ctx)
        where TEntity : AuditableEntity
    {
        Expression<Func<TEntity, bool>> clause = e =>
            ctx.CompanyFilterActive == false || ctx.AllowedCompanyIds.Contains(e.CompanyId);

        return clause;
    }

    private static LambdaExpression BuildTenantClause<TEntity>(IScopedQueryFilterContext ctx)
        where TEntity : AuditableEntity
    {
        Expression<Func<TEntity, bool>> clause = e => e.TenantId == ctx.CurrentTenantId;

        return clause;
    }

    private sealed class ParameterRebinder(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
        {
            return node == from ? to : base.VisitParameter(node);
        }
    }

    private sealed class CompanyIdDetector : ExpressionVisitor
    {
        public bool Found { get; private set; }

        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Member.Name == nameof(AuditableEntity.CompanyId)
                && node.Member.DeclaringType is not null
                && typeof(AuditableEntity).IsAssignableFrom(node.Member.DeclaringType))
            {
                Found = true;
            }

            return base.VisitMember(node);
        }
    }

    private sealed class TenantIdDetector(Type entityClrType) : ExpressionVisitor
    {
        public bool Found { get; private set; }

        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Member.Name.EndsWith("TenantId", StringComparison.Ordinal)
                && node.Member.DeclaringType is not null
                && node.Member.DeclaringType.IsAssignableFrom(entityClrType))
            {
                Found = true;
            }

            return base.VisitMember(node);
        }
    }
}
