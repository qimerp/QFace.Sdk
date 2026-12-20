namespace QimErp.Shared.Common.Sync;

/// <summary>Reads deleted and inactive rows too, always within <c>tenantId</c>; owners are only rows with a different Id.</summary>
public static class EmployeeIdentityResolver
{
    public static async Task<(T? SameId, T? EmailOwner, T? CodeOwner)> FindAsync<T>(
        IQueryable<T> set,
        string tenantId,
        Guid id,
        string? email,
        string? code,
        CancellationToken cancellationToken = default)
        where T : EmployeeBase
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);

        var hasEmail = !string.IsNullOrWhiteSpace(email);
        var hasCode = !string.IsNullOrWhiteSpace(code);

        var candidates = await set
            .IgnoreQueryFilters()
            .Where(e => e.TenantId == tenantId)
            .Where(e => e.Id == id || (hasEmail && e.Email == email) || (hasCode && e.Code == code))
            .ToListAsync(cancellationToken);

        var sameId = candidates.FirstOrDefault(e => e.Id == id);
        var emailOwner = hasEmail
            ? candidates.FirstOrDefault(e => e.Id != id && string.Equals(e.Email, email, StringComparison.OrdinalIgnoreCase))
            : null;
        var codeOwner = hasCode
            ? candidates.FirstOrDefault(e => e.Id != id && string.Equals(e.Code, code, StringComparison.Ordinal))
            : null;

        return (sameId, emailOwner, codeOwner);
    }
}
