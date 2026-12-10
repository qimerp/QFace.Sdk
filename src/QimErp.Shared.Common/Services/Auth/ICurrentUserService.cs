using System.Security.Claims;

namespace QimErp.Shared.Common.Services.Auth;

public interface ICurrentUserService
{
    /// <summary>Empty when unavailable (design-time, some consumers).</summary>
    string GetCorrelationId();

    /// <summary>AsyncLocal ambient identity for non-HTTP contexts; call once at the job entry point and pair with ClearContext.</summary>
    void SetContext(string tenantId, string userEmail, string? userName = null, string? userId = null);

    /// <summary>Clears the ambient context set by <see cref="SetContext"/>. Call in a finally block.</summary>
    void ClearContext();

    bool IsAuthenticated { get; }
    string GetUserId();
    string? GetRole();
    List<string> GetUserRoles();
    string GetTenantId();
    string? GetToken();
    IEnumerable<Claim> GetClaims();
    string GetUserEmail();
    string GetUserName();
    string? GetDomainName();
    string? GetLanguage();
    string? GetTimeZone();
    string? GetCompanyName();
    string? GetEmployeeId();
    string? GetRankId();
    string? GetRankName();
    string? GetOrganizationalUnitId();
    string? GetOrganizationalUnitName();
    List<string> GetRoleIds();

    /// <summary>Permission codes carried by the caller's token. Empty — never null — when no permission claim is present.</summary>
    IReadOnlyList<string> GetPermissions();
}
