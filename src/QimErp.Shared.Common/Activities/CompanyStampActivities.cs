using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Services;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.Workflows;
using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities;

public sealed class CompanyStampActivities<TContext>(TContext context, ILogger<CompanyStampActivities<TContext>>? logger = null)
    where TContext : DbContext
{
    private static readonly MethodInfo StampEntityTypeMethod =
        typeof(CompanyStampActivities<TContext>).GetMethod(nameof(StampEntityTypeAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    [Activity("StampCompanyOnExistingRows")]
    public async Task<CompanyStampResult> StampCompanyOnExistingRowsAsync(CompanyStampRequest request)
    {
        var ct = ActivityExecutionContext.Current.CancellationToken;

        if (string.IsNullOrWhiteSpace(request.TenantId) || string.IsNullOrWhiteSpace(request.CompanyId))
        {
            return new CompanyStampResult { Success = false, ErrorMessage = "TenantId and CompanyId are required to stamp existing rows." };
        }

        using var stamp = CompanyStampScope.Enter(request.CompanyId);

        var stamped = 0;
        var targets = context.Model.GetEntityTypes()
            .Where(t => t.ClrType is { IsAbstract: false }
                        && typeof(AuditableEntity).IsAssignableFrom(t.ClrType)
                        && !typeof(ITenantWideEntity).IsAssignableFrom(t.ClrType)
                        && !typeof(ISharedCatalogEntity).IsAssignableFrom(t.ClrType)
                        && !typeof(AppSetting).IsAssignableFrom(t.ClrType)
                        && !typeof(EntityCodeConfig).IsAssignableFrom(t.ClrType)
                        && !typeof(EntityCodeReservation).IsAssignableFrom(t.ClrType))
            .Select(t => t.ClrType)
            .Distinct()
            .ToList();

        foreach (var clrType in targets)
        {
            var task = (Task<int>)StampEntityTypeMethod
                .MakeGenericMethod(clrType)
                .Invoke(this, [request.TenantId, request.CompanyId, ct])!;
            stamped += await task;
        }

        // Lets the metadata-only stamp past the edit-blocked validation on in-progress workflow entities.
        using var engineScope = WorkflowEngineScope.Enter();
        await context.SaveChangesAsync(ct);

        logger?.LogInformation(
            "tenant={TenantId} company={CompanyId} rows={Rows}",
            request.TenantId, request.CompanyId, stamped);

        return new CompanyStampResult { Success = true, RowsStamped = stamped };
    }

    private async Task<int> StampEntityTypeAsync<TEntity>(string tenantId, string companyId, CancellationToken ct)
        where TEntity : AuditableEntity
    {
        var rows = await context.Set<TEntity>()
            .Where(e => e.TenantId == tenantId && e.CompanyId == string.Empty && !e.IsGlobal)
            .ToListAsync(ct);

        foreach (var row in rows) row.CompanyId = companyId;
        return rows.Count;
    }
}
