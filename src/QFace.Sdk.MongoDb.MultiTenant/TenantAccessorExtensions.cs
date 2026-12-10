namespace QFace.Sdk.MongoDb.MultiTenant;

public static class TenantAccessorExtensions
{
    /// <summary>Runs the action as the given tenant, then restores the previous tenant context.</summary>
    public static void AsTenant(this ITenantAccessor tenantAccessor, string tenantId, Action action)
    {
        tenantAccessor.ExecuteWithTenant(tenantId, action);
    }

    /// <summary>Runs the function as the given tenant, then restores the previous tenant context.</summary>
    public static T AsTenant<T>(this ITenantAccessor tenantAccessor, string tenantId, Func<T> func)
    {
        return tenantAccessor.ExecuteWithTenant(tenantId, func);
    }

    /// <summary>Runs the async action as the given tenant, then restores the previous tenant context.</summary>
    public static Task AsTenantAsync(this ITenantAccessor tenantAccessor, string tenantId, Func<Task> func)
    {
        return tenantAccessor.ExecuteWithTenantAsync(tenantId, func);
    }

    /// <summary>Runs the async function as the given tenant, then restores the previous tenant context.</summary>
    public static Task<T> AsTenantAsync<T>(this ITenantAccessor tenantAccessor, string tenantId, Func<Task<T>> func)
    {
        return tenantAccessor.ExecuteWithTenantAsync(tenantId, func);
    }
}