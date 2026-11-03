namespace QimErp.Shared.Common.Options;

/// <summary>
/// Configuration for internal API authentication (service-to-service calls from Platform Orchestration).
/// </summary>
public class InternalApiOptions
{
    public const string SectionName = "InternalApi";

    /// <summary>
    /// Expected value of X-Internal-Api-Key header. Empty rejects every request guarded by
    /// <c>InternalApiAuthFilter</c>; a service exposing /internal routes must configure it.
    /// </summary>
    public string ExpectedApiKey { get; set; } = string.Empty;

    /// <summary>
    /// When true, <c>InternalApiSignedTenantFilter</c> lets callers without a signed tenant header
    /// fall back to a <c>tenantId</c> query parameter. Set false once every caller signs.
    /// </summary>
    public bool AllowLegacyTenantQuery { get; set; } = true;

    /// <summary>Maximum age or clock skew of a signed tenant header.</summary>
    public TimeSpan SignedTenantValidity { get; set; } = TimeSpan.FromMinutes(2);
}
