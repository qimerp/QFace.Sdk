using System.Security.Claims;
using QFace.Sdk.Temporal.Interceptors;
using QimErp.Shared.Common.Middlewares;

namespace QimErp.Shared.Common.Services.Auth;

public class UserContextService(
    IHttpContextAccessor httpContextAccessor,
    ILogger<UserContextService> logger) : ICurrentUserService, ITenantContextSetter
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    private readonly ILogger<UserContextService> _logger = logger;
    private static readonly AsyncLocal<UserContext?> Context = new();

    public void SetContext(string tenantId, string userEmail, string? userName = null, string? userId = null)
    {
        Context.Value = new UserContext
        {
            TenantId = tenantId,
            UserId = userId ?? "system",
            UserEmail = userEmail,
            UserName = userName ?? "system",
            Timestamp = DateTime.UtcNow
        };
    }

    public void ClearContext()
    {
        Context.Value = null;
    }

    void ITenantContextSetter.SetTenantContext(string tenantId, string userEmail, string? userName, string? userId)
        => SetContext(tenantId, userEmail, userName, userId);

    void ITenantContextSetter.ClearTenantContext()
        => ClearContext();

    public string GetCorrelationId()
    {
        var http = _httpContextAccessor.HttpContext;
        if (http?.Items.TryGetValue(CorrelationIdMiddleware.HttpContextItemKey, out var v) == true &&
            v is string s && !string.IsNullOrWhiteSpace(s))
            return s;

        return string.Empty;
    }

    public string GetUserId()
    {
        if (Context.Value != null)
            return Context.Value.UserId;
        
        return GetClaim(ClaimTypes.NameIdentifier) ?? "";
    }

    public string? GetRole()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim(ClaimTypes.Role);
    }

    // An empty GetUserRoles() here means roles unknown (background context), never unrestricted.
    public bool AreRolesKnown => Context.Value == null;

    public List<string> GetUserRoles()
    {
        if (!AreRolesKnown)
            return [];

        return ExtractRoleClaims(Claims);
    }

    public string GetTenantId()
    {
        if (Context.Value != null)
            return NormalizeTenantId(Context.Value.TenantId) ?? string.Empty;
        
        var tenantIdFromClaims = GetClaim("tenantId") ?? GetClaim("TenantId");
        if (!string.IsNullOrWhiteSpace(tenantIdFromClaims))
        {
            return NormalizeTenantId(tenantIdFromClaims) ?? string.Empty;
        }
        
        return string.Empty;
    }

    private static string? NormalizeTenantId(string? tenantId)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            return tenantId;

        return Guid.TryParse(tenantId.Trim(), out var g) ? g.ToString("D") : tenantId.Trim();
    }

    public string? GetToken()
    {
        if (Context.Value != null)
            return null;
        
        var authHeader = _httpContextAccessor.HttpContext?.Request.Headers["Authorization"].FirstOrDefault();
        return authHeader?.Replace("Bearer ", string.Empty);
    }

    public IEnumerable<Claim> GetClaims()
    {
        if (Context.Value != null)
        {
            var context = Context.Value;
            return
            [
                new Claim("TenantId", context.TenantId ?? string.Empty),
                new Claim(ClaimTypes.NameIdentifier, context.UserId),
                new Claim(ClaimTypes.Email, context.UserEmail ?? string.Empty),
                new Claim(ClaimTypes.Name, context.UserName ?? string.Empty)
            ];
        }
        
        return _httpContextAccessor.HttpContext?.User.Claims ?? [];
    }

    public string GetUserEmail()
    {
        if (Context.Value != null)
            return (Context.Value.UserEmail ?? string.Empty).Trim();
        
        var email = GetClaim(ClaimTypes.Email)
                    ?? GetClaim("email")
                    ?? GetClaim("unique_name");

        if (string.IsNullOrWhiteSpace(email))
        {
            var preferred = GetClaim("preferred_username");
            // Avoid treating non-email UPNs as login email (would break employee lookup by email).
            if (!string.IsNullOrWhiteSpace(preferred) && preferred.Contains('@', StringComparison.Ordinal))
                email = preferred;
        }

        return (email ?? string.Empty).Trim();
    }

    public string GetUserName()
    {
        if (Context.Value != null)
            return Context.Value.UserName ?? string.Empty;
        
        return GetClaim(ClaimTypes.Name) ?? "";
    }

    public string? GetDomainName()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("domainName") ?? GetClaim("DomainName");
    }

    public string? GetLanguage()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("language") ?? GetClaim("Language");
    }

    public string? GetTimeZone()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("timeZone") ?? GetClaim("TimeZone");
    }

    public string? GetCompanyName()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("companyName") ?? GetClaim("CompanyName");
    }

    public string? GetEmployeeId()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("employeeId");
    }

    public string? GetRankId()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("rankId");
    }

    public string? GetRankName()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("rankName");
    }

    public string? GetOrganizationalUnitId()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("ouId");
    }

    public string? GetOrganizationalUnitName()
    {
        if (Context.Value != null)
            return null;
        
        return GetClaim("ouName");
    }

    public List<string> GetRoleIds()
    {
        if (Context.Value != null)
            return [];
        
        var roleIds = GetClaim("roleIds");
        if (string.IsNullOrWhiteSpace(roleIds))
            return [];
        
        return roleIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    public IReadOnlyList<string> GetPermissions()
    {
        if (Context.Value != null)
            return [];

        return ExtractPermissionClaims(Claims);
    }

    public bool IsAuthenticated
    {
        get
        {
            if (Context.Value == null && _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated != true)
                return false;

            var userId = GetUserId();
            return !string.IsNullOrEmpty(userId) && userId != "system" && userId != "anonymous";
        }
    }

    internal static List<string> ExtractRoleClaims(IEnumerable<Claim> claims) =>
        claims
            .Where(c => c.Type == ClaimTypes.Role || c.Type == "role" || c.Type == "roles")
            .SelectMany(ParseRoleClaimValue)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    internal static List<string> ExtractPermissionClaims(IEnumerable<Claim> claims) =>
        claims
            .Where(c => c.Type is "permissions" or "permission")
            .SelectMany(ParsePermissionClaimValue)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IEnumerable<string> ParseRoleClaimValue(Claim claim)
    {
        var trimmed = claim.Value.Trim();
        if (trimmed.Length == 0)
            yield break;

        if (TryParseJsonStringArray(trimmed, out var items))
        {
            foreach (var item in items)
                yield return item;
            yield break;
        }

        yield return trimmed;
    }

    private static IEnumerable<string> ParsePermissionClaimValue(Claim claim)
    {
        var trimmed = claim.Value.Trim();
        if (trimmed.Length == 0)
            yield break;

        if (TryParseJsonStringArray(trimmed, out var items))
        {
            foreach (var item in items)
                yield return item;
            yield break;
        }

        foreach (var token in trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            yield return token;
    }

    private static bool TryParseJsonStringArray(string value, out List<string> items)
    {
        items = [];
        if (value.Length < 2 || value[0] != '[' || value[^1] != ']')
            return false;

        try
        {
            using var doc = JsonDocument.Parse(value);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var element in doc.RootElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.String)
                    return false;

                var text = element.GetString()?.Trim();
                if (!string.IsNullOrEmpty(text))
                    items.Add(text);
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public bool IsStaff =>
        HasActor("staff") || HasAnyRole("Recruiter", "HR", "HiringManager", "Admin");

    public bool IsCandidate =>
        HasActor("candidate") || AudienceContains("careers");

    public bool IsSystem =>
        HasActor("system") || HasAnyScope("system", "svc", "jobs");

    public Guid? UserGuid => Guid.TryParse(GetUserId(), out var g) ? g : null;
    public Guid? TenantGuid => Guid.TryParse(GetTenantId(), out var g) ? g : null;

    

    private string? GetClaim(string claimType)
    {
        return Claims.FirstOrDefault(c => c.Type.Equals(claimType, StringComparison.OrdinalIgnoreCase))?.Value;
    }
    private bool HasActor(string expected)
    {
        var a = Find("actor") ?? Find("actor_kind");
        return a != null && a.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    private bool HasAnyRole(params string[] roles)
    {
        return GetUserRoles().Any(r => roles.Any(x => r.Equals(x, StringComparison.OrdinalIgnoreCase)));
    }
    private bool HasAnyScope(params string[] scopes)
    {
        var scopeVals = Claims.Where(c => c.Type == "scope" || c.Type == "scp")
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return scopeVals.Any(s => scopes.Any(x => s.Equals(x, StringComparison.OrdinalIgnoreCase)));
    }

    private bool AudienceContains(string value)
    {
        var aud = Claims.Where(c => c.Type == "aud").Select(c => c.Value);
        return aud.Any(a => a.Contains(value, StringComparison.OrdinalIgnoreCase));
    }
    
    private IEnumerable<Claim> Claims => GetClaims();
    private string? Find(string type) => Claims.FirstOrDefault(c => c.Type == type)?.Value;

    private class UserContext
    {
        public string? TenantId { get; set; }
        public string UserId { get; set; } = "system";
        public string? UserEmail { get; set; }
        public string? UserName { get; set; }
        public DateTime Timestamp { get; set; }
    }
}

public static class CurrentUserServiceExtensions
    {
        public static IEnumerable<Claim> Claims(this ICurrentUserService u) =>
            u?.GetClaims() ?? Array.Empty<Claim>();

        public static string? GetClaim(this ICurrentUserService u, string type) =>
            u.Claims().FirstOrDefault(c => c.Type == type)?.Value;

        public static bool TryGetClaim(this ICurrentUserService u, string type, out string? value)
        {
            value = u.GetClaim(type);
            return !string.IsNullOrEmpty(value);
        }

        // False outside an HTTP request; check before reading anything into an empty role list.
        public static bool AreRolesKnown(this ICurrentUserService u) =>
            u is not UserContextService concrete || concrete.AreRolesKnown;

        public static List<string> GetRoles(this ICurrentUserService u)
        {
            if (u is UserContextService concrete)
                return concrete.GetUserRoles();

            return UserContextService.ExtractRoleClaims(u.Claims());
        }

        public static bool HasRole(this ICurrentUserService u, string role) =>
            u.GetRoles().Any(r => r.Equals(role, StringComparison.OrdinalIgnoreCase));

        public static bool HasAnyRole(this ICurrentUserService u, params string[] roles)
        {
            if (roles is null || roles.Length == 0) return false;
            var set = u.GetRoles();
            return roles.Any(r => set.Any(x => x.Equals(r, StringComparison.OrdinalIgnoreCase)));
        }

        public static bool HasAllRoles(this ICurrentUserService u, params string[] roles)
        {
            if (roles is null || roles.Length == 0) return true;
            var set = u.GetRoles();
            return roles.All(r => set.Any(x => x.Equals(r, StringComparison.OrdinalIgnoreCase)));
        }

        public static List<string> GetScopes(this ICurrentUserService u)
        {
            return u.Claims()
                .Where(c => c.Type == "scope" || c.Type == "scp")
                .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static bool HasScope(this ICurrentUserService u, string scope) =>
            u.GetScopes().Any(s => s.Equals(scope, StringComparison.OrdinalIgnoreCase));

        public static bool HasAnyScope(this ICurrentUserService u, params string[] scopes)
        {
            if (scopes is null || scopes.Length == 0) return false;
            var set = u.GetScopes();
            return scopes.Any(s => set.Any(x => x.Equals(s, StringComparison.OrdinalIgnoreCase)));
        }

        public static List<string> GetAudiences(this ICurrentUserService u) =>
            u.Claims().Where(c => c.Type == "aud").Select(c => c.Value).ToList();

        public static bool AudienceContains(this ICurrentUserService u, string value) =>
            u.GetAudiences().Any(a => a?.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0);

        public static bool IsAuthenticated(this ICurrentUserService u)
        {
            if (u is UserContextService concrete) return concrete.IsAuthenticated;
            var userId = u.GetUserId();
            return !string.IsNullOrEmpty(userId) && userId != "system" && userId != "anonymous";
        }

        public static bool IsStaff(this ICurrentUserService u)
        {
            if (u is UserContextService concrete) return concrete.IsStaff;
            return u.HasAnyRole("Recruiter", "HR", "HiringManager", "Admin")
                   || u.GetClaim("actor")?.Equals("staff", StringComparison.OrdinalIgnoreCase) == true
                   || u.GetClaim("actor_kind")?.Equals("staff", StringComparison.OrdinalIgnoreCase) == true;
        }

        public static bool IsCandidate(this ICurrentUserService u)
        {
            if (u is UserContextService concrete) return concrete.IsCandidate;
            return u.GetClaim("actor")?.Equals("candidate", StringComparison.OrdinalIgnoreCase) == true
                   || u.GetClaim("actor_kind")?.Equals("candidate", StringComparison.OrdinalIgnoreCase) == true
                   || u.AudienceContains("careers");
        }

        public static bool IsSystem(this ICurrentUserService u)
        {
            if (u is UserContextService concrete) return concrete.IsSystem;
            return u.GetClaim("actor")?.Equals("system", StringComparison.OrdinalIgnoreCase) == true
                   || u.GetClaim("actor_kind")?.Equals("system", StringComparison.OrdinalIgnoreCase) == true
                   || u.HasAnyScope("system", "svc", "jobs");
        }

        public static Guid? UserGuid(this ICurrentUserService u)
        {
            var id = u.GetUserId();
            return Guid.TryParse(id, out var g) ? g : null;
        }

        public static Guid? TenantGuid(this ICurrentUserService u)
        {
            var id = u.GetTenantId();
            return Guid.TryParse(id, out var g) ? g : null;
        }

        /// <summary>Reads the candidate_id/cid claim, falling back to UserGuid when IsCandidate.</summary>
        public static Guid? CandidateGuid(this ICurrentUserService u)
        {
            var cid = u.GetClaim("candidate_id") ?? u.GetClaim("cid");
            if (Guid.TryParse(cid, out var g)) return g;
            return u.IsCandidate() ? u.UserGuid() : null;
        }

        public static string? Email(this ICurrentUserService u)
        {
            var e = u.GetUserEmail();
            return string.IsNullOrWhiteSpace(e) ? (u.GetClaim("email") ?? u.GetClaim(ClaimTypes.Email)) : e;
        }

        public static string? FullName(this ICurrentUserService u)
        {
            var n = u.GetUserName();
            return string.IsNullOrWhiteSpace(n) ? (u.GetClaim("name") ?? u.GetClaim(ClaimTypes.Name)) : n;
        }
    }