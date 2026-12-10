using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using QimErp.Shared.Common.Services.Employees;

namespace QimErp.Shared.Common.Filters;

public static class InternalServiceSignature
{
    public const string TenantHeader = "X-Internal-Tenant";
    public const string TimestampHeader = "X-Internal-Timestamp";
    public const string SignatureHeader = "X-Internal-Signature";
    public const string StatutorySignatureHeader = "X-Internal-Statutory-Signature";

    public static string Sign(string key, string tenantId, string method, string path, DateTimeOffset timestamp) =>
        Convert.ToHexString(Compute(key, tenantId, method, path, timestamp.ToUnixTimeSeconds(), scope: null));

    public static bool Verify(string key, string tenantId, string method, string path,
        string timestampHeader, string signatureHeader, TimeSpan validity, DateTimeOffset now) =>
        Verify(key, tenantId, method, path, timestampHeader, signatureHeader, validity, now, scope: null);

    public static string SignStatutory(string key, string tenantId, string method, string path, DateTimeOffset timestamp) =>
        Convert.ToHexString(Compute(key, tenantId, method, path, timestamp.ToUnixTimeSeconds(),
            EmployeeSyncProjectionClient.IncludeStatutoryFlag));

    public static bool VerifyStatutory(string key, string tenantId, string method, string path,
        string timestampHeader, string signatureHeader, TimeSpan validity, DateTimeOffset now) =>
        Verify(key, tenantId, method, path, timestampHeader, signatureHeader, validity, now,
            EmployeeSyncProjectionClient.IncludeStatutoryFlag);

    private static bool Verify(string key, string tenantId, string method, string path,
        string timestampHeader, string signatureHeader, TimeSpan validity, DateTimeOffset now, string? scope)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrWhiteSpace(tenantId) || validity <= TimeSpan.Zero
            || !long.TryParse(timestampHeader, NumberStyles.None, CultureInfo.InvariantCulture, out var unix)
            || unix < DateTimeOffset.MinValue.ToUnixTimeSeconds() || unix > DateTimeOffset.MaxValue.ToUnixTimeSeconds()
            || Math.Abs(now.ToUnixTimeSeconds() - unix) > validity.TotalSeconds)
            return false;

        byte[] provided;
        try { provided = Convert.FromHexString(signatureHeader); }
        catch (FormatException) { return false; }
        return CryptographicOperations.FixedTimeEquals(provided, Compute(key, tenantId, method, path, unix, scope));
    }

    private static byte[] Compute(string key, string tenantId, string method, string path, long unix, string? scope)
    {
        var canonical = string.Join('\n',
            tenantId, method.ToUpperInvariant(), path.ToLowerInvariant(), unix.ToString(CultureInfo.InvariantCulture));
        if (scope is not null)
            canonical = string.Join('\n', canonical, scope);
        return HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(canonical));
    }
}
