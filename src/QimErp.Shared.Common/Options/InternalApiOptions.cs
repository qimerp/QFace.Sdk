namespace QimErp.Shared.Common.Options;

/// <summary>
/// Configuration for internal API authentication (service-to-service calls from Platform Orchestration).
/// </summary>
public class InternalApiOptions
{
    public const string SectionName = "InternalApi";
    public const string StatutoryDataKeyConfigKey = SectionName + ":" + nameof(StatutoryDataKey);
    public const int MinimumStatutoryDataKeyBytes = 32;

    /// <summary>
    /// Expected value of X-Internal-Api-Key header. Empty rejects every request guarded by
    /// <c>InternalApiAuthFilter</c>; a service exposing /internal routes must configure it.
    /// </summary>
    public string ExpectedApiKey { get; set; } = string.Empty;
    public TimeSpan SignedTenantValidity { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Held only by CoreHr and Payroll; must differ from <see cref="ExpectedApiKey"/>. Empty denies SSNIT/TIN.</summary>
    public string StatutoryDataKey { get; set; } = string.Empty;

    /// <summary>Base64 keys are measured by decoded bytes; any other key by its UTF-8 bytes.</summary>
    public static bool IsStrongStatutoryDataKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        var decoded = new byte[key.Length];
        var bytes = Convert.TryFromBase64String(key, decoded, out var written)
            ? written
            : System.Text.Encoding.UTF8.GetByteCount(key);
        return bytes >= MinimumStatutoryDataKeyBytes;
    }
}
