using System.Security.Cryptography;
using QimErp.Shared.Common.Security;
using Xunit;

namespace QimErp.Shared.Common.Tests.Security;

public sealed class DedicatedTenantFieldProtectorTests
{
    private static readonly Guid Tenant = Guid.Parse("15856b2a-e5c4-487a-a13a-af6b6873b551");
    private static readonly Guid Record = Guid.Parse("a44f5581-5d9b-4982-bab9-fc88c5198dfa");
    private static readonly Guid Version = Guid.Parse("609d99db-1fec-4da3-a63e-8a97b2673127");
    private const string Purpose = "core-hr/office-email";

    [Theory]
    [InlineData("Adwoa Bɔateng")]
    [InlineData("")]
    public void Protect_uses_unique_nonces_and_round_trips(string plaintext)
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var envelope = DedicatedTenantFieldProtector.Protect(plaintext, Tenant, Record, Purpose, Version, key);

        Assert.NotEqual(envelope, DedicatedTenantFieldProtector.Protect(plaintext, Tenant, Record, Purpose, Version, key));
        Assert.Equal(Version, DedicatedTenantFieldProtector.ReadKeyVersion(envelope));
        Assert.Equal(plaintext, DedicatedTenantFieldProtector.Unprotect(envelope, Tenant, Record, Purpose, Version, key));
    }

    [Fact]
    public void Unprotect_rejects_wrong_tenant_record_module_field_and_key()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var envelope = DedicatedTenantFieldProtector.Protect("office email", Tenant, Record, Purpose, Version, key);

        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(envelope,
            Guid.NewGuid(), Record, Purpose, Version, key));
        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(envelope,
            Tenant, Guid.NewGuid(), Purpose, Version, key));
        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(envelope,
            Tenant, Record, "platform/office-email", Version, key));
        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(envelope,
            Tenant, Record, "core-hr/personal-email", Version, key));
        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(envelope,
            Tenant, Record, Purpose, Version, RandomNumberGenerator.GetBytes(32)));
    }

    [Fact]
    public void Unprotect_authenticates_key_version_and_ciphertext()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var envelope = DedicatedTenantFieldProtector.Protect("office email", Tenant, Record, Purpose, Version, key);
        var differentVersion = Guid.NewGuid();
        var headerEnd = envelope.LastIndexOf(':') + 1;
        var bytes = Convert.FromBase64String(envelope[headerEnd..]);
        bytes[^1] ^= 1;

        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(envelope,
            Tenant, Record, Purpose, differentVersion, key));
        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(
            envelope.Replace(Version.ToString("D"), differentVersion.ToString("D"), StringComparison.Ordinal),
            Tenant, Record, Purpose, differentVersion, key));
        Assert.ThrowsAny<CryptographicException>(() => DedicatedTenantFieldProtector.Unprotect(
            envelope[..headerEnd] + Convert.ToBase64String(bytes), Tenant, Record, Purpose, Version, key));
    }

    [Fact]
    public void Unprotect_rejects_unknown_legacy_and_noncanonical_formats()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var envelope = DedicatedTenantFieldProtector.Protect("office email", Tenant, Record, Purpose, Version, key);

        var invalid = new[]
        {
            new PiiFieldProtector(key).Protect("legacy"),
            envelope.Replace(":v1:", ":v2:", StringComparison.Ordinal),
            envelope.Replace(Version.ToString("D"), Version.ToString("D").ToUpperInvariant(), StringComparison.Ordinal),
            $"dedicated:v1:{Version:D}:not-base64",
            $"dedicated:v1:{Version:D}:eA==",
            envelope + "\n",
        };

        foreach (var value in invalid)
            Assert.ThrowsAny<CryptographicException>(() =>
                DedicatedTenantFieldProtector.Unprotect(value, Tenant, Record, Purpose, Version, key));
    }

    [Fact]
    public void Protect_requires_a_tenant_key_version_and_canonical_field_purpose()
    {
        var key = RandomNumberGenerator.GetBytes(32);

        Assert.Throws<ArgumentException>(() => DedicatedTenantFieldProtector.Protect("value", Guid.Empty, Record,
            Purpose, Version, key));
        Assert.Throws<ArgumentException>(() => DedicatedTenantFieldProtector.Protect("value", Tenant, Guid.Empty,
            Purpose, Version, key));
        Assert.Throws<ArgumentException>(() => DedicatedTenantFieldProtector.Protect("value", Tenant, Record,
            Purpose, Guid.Empty, key));
        Assert.Throws<ArgumentException>(() => DedicatedTenantFieldProtector.Protect("value", Tenant, Record,
            Purpose, Version, key.AsSpan(0, 16)));
        Assert.Throws<ArgumentException>(() => DedicatedTenantFieldProtector.Protect("value", Tenant, Record,
            "core-hr/employee/office-email", Version, key));
    }
}
