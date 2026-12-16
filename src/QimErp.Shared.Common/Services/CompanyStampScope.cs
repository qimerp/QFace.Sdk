using QimErp.Shared.Common.Services.MultiTenancy;

namespace QimErp.Shared.Common.Services;

/// <summary>Company stamp override for Temporal activities, background jobs and seeders that have no request-scoped company.</summary>
public static class CompanyStampScope
{
    private static readonly AsyncLocal<(string CompanyId, bool Priority)?> Override = new();

    /// <summary>An entered scope of <c>""</c> is an explicit tenant-shared target, not "unset".</summary>
    public static bool TryGetOverride(out string companyId)
    {
        var current = Override.Value;
        if (current is null)
        {
            companyId = string.Empty;
            return false;
        }

        companyId = current.Value.CompanyId;
        return true;
    }

    /// <summary>True only inside <see cref="EnterSharedOverActiveCompany"/> or <see cref="EnterCompanyOf"/>; that target wins over the active company.</summary>
    public static bool TryGetPriorityOverride(out string companyId)
    {
        var current = Override.Value;
        if (current is not { Priority: true })
        {
            companyId = string.Empty;
            return false;
        }

        companyId = current.Value.CompanyId;
        return true;
    }

    public static IDisposable Enter(string companyId) => Push(companyId ?? string.Empty, priority: false);

    /// <summary>Stamp <c>""</c> — reference and lookup seeding that is genuinely tenant-wide.</summary>
    public static IDisposable EnterShared() => Enter(string.Empty);

    /// <summary>Refuses a caller holding a company list with no active selection; the row would otherwise be served to every company in the tenant.</summary>
    public static IDisposable EnterSharedAsTenantWideWriter(string subject)
    {
        var scope = CompanyContext.CurrentScope;
        if (scope.IsTenantWideWriter)
            return EnterShared();

        throw new AppSettingScopeViolationException(
            $"{subject} has no company write target: {scope.RealCompanyIds.Count()} company/companies are in scope " +
            "and none was selected as active. Send the X-Company-Id header to choose one.");
    }

    /// <summary>Stamps <c>""</c> on every blank Added row in the wrapped save even when a company is active; refuses a caller filtered to a company list.</summary>
    public static IDisposable EnterSharedOverActiveCompany(string subject)
    {
        var scope = CompanyContext.CurrentScope;
        if (scope.IsTenantWideWriter)
            return Push(string.Empty, priority: true);

        throw new AppSettingScopeViolationException(
            $"{subject} cannot be shared with every company: the caller is limited to {scope.RealCompanyIds.Count()} " +
            "company/companies. Only a caller with tenant-wide access can create a record for all companies.");
    }

    /// <summary>Stamps the owner's company on every blank Added row in the wrapped save, ahead of the active company; pass an owner loaded through the company filter.</summary>
    public static IDisposable EnterCompanyOf(AuditableEntity owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (owner.Created == default)
            throw new InvalidOperationException("EnterCompanyOf needs a saved owner row.");

        var ambientTenantId = new TenantContext().TenantId;
        if (!string.IsNullOrWhiteSpace(ambientTenantId)
            && !string.Equals(ambientTenantId, owner.TenantId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("EnterCompanyOf needs an owner from the current tenant.");

        return Push(owner.CompanyId ?? string.Empty, priority: true);
    }

    private static IDisposable Push(string companyId, bool priority)
    {
        var previous = Override.Value;
        Override.Value = (companyId, priority);
        return new Restorer(previous);
    }

    private sealed class Restorer((string CompanyId, bool Priority)? previous) : IDisposable
    {
        public void Dispose() => Override.Value = previous;
    }
}
