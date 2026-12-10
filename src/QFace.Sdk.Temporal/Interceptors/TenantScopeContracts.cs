namespace QFace.Sdk.Temporal.Interceptors;

/// <summary>Seeds the ambient user identity used for audit stamping during an activity.</summary>
public interface ITenantContextSetter
{
    void SetTenantContext(string tenantId, string userEmail, string? userName = null, string? userId = null);
    void ClearTenantContext();
}

/// <summary>Seeds the ambient tenant read by EF Core global query filters.</summary>
public interface ITenantScopeSetter
{
    void SetTenantScope(string? tenantId);
    void ClearTenantScope();
}

/// <summary>Seeds the ambient company scope read by EF Core company filters and the audit stamp.</summary>
public interface ICompanyScopeSetter
{
    void SetCompanyScope(string? activeCompanyId, IReadOnlyCollection<string>? allowedCompanyIds, bool filterActive);
    void ClearCompanyScope();
}

/// <summary>Reads the ambient tenant that outbound workflow starts carry in the tenant header.</summary>
public interface IAmbientTenantAccessor
{
    string? TenantId { get; }
}

/// <summary>Lets an activity run without a tenant header; it has no tenant scope, so tenant-filtered reads return nothing.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, Inherited = true)]
public sealed class CrossTenantActivityAttribute : Attribute;

/// <summary>Overrides the tenant header for workflow starts inside the scope; use from a CrossTenantActivityAttribute sweep.</summary>
public static class TemporalTenantScope
{
    private static readonly AsyncLocal<string?> Override = new();

    internal static string? Current => Override.Value;

    public static IDisposable Begin(string tenantId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        var previous = Override.Value;
        Override.Value = tenantId;
        return new Restore(previous);
    }

    private sealed class Restore(string? previous) : IDisposable
    {
        public void Dispose() => Override.Value = previous;
    }
}
