using QimErp.Shared.Common.Services.MultiTenancy;

namespace QimErp.Shared.Common.Middlewares;

public class TenantContextMiddleware
{
    private readonly RequestDelegate _next;

    public TenantContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext, ICurrentUserService currentUserService)
    {
        var tenantId = NormalizeTenantId(currentUserService.GetTenantId());
        tenantContext.SetTenant(tenantId);
        try
        {
            await _next(context);
        }
        finally
        {
            tenantContext.SetTenant(null);
        }
    }

    /// <summary>Tenant ids must match the stored casing: PostgreSQL string equality is case-sensitive.</summary>
    internal static string? NormalizeTenantId(string? tenantId)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            return tenantId;

        return Guid.TryParse(tenantId.Trim(), out var g) ? g.ToString("D") : tenantId.Trim();
    }
}

public static class TenantContextMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContext(this IApplicationBuilder app)
    {
        return app.UseMiddleware<TenantContextMiddleware>();
    }
}

