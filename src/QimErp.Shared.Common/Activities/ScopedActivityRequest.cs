namespace QimErp.Shared.Common.Activities;

/// <summary>Base shape for activity requests; TenantId must equal the tenant header, CompanyId narrows the company scope.</summary>
public record ScopedActivityRequest(
    string TenantId,
    string CompanyId,
    string UserId,
    string UserEmail,
    string UserName);
