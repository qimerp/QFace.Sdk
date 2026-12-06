using System.Security.Cryptography;
using System.Text;

namespace QimErp.Shared.Common.Security;

public static class DedicatedTenantFieldProtector
{
    private const string EnvelopePrefix = "dedicated:v1:";
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private const int HeaderLength = NonceLength + TagLength;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static string Protect(string plaintext, Guid tenantId, Guid recordId, string fieldPurpose, Guid keyVersion,
        ReadOnlySpan<byte> key)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var context = CreateContext(tenantId, recordId, fieldPurpose, keyVersion, key);
        var plainBytes = Utf8.GetBytes(plaintext);
        try
        {
            var payload = new byte[checked(HeaderLength + plainBytes.Length)];
            var nonce = payload.AsSpan(0, NonceLength);
            RandomNumberGenerator.Fill(nonce);
            using var aes = new AesGcm(key, TagLength);
            aes.Encrypt(nonce, plainBytes, payload.AsSpan(HeaderLength),
                payload.AsSpan(NonceLength, TagLength), context);
            return $"{EnvelopePrefix}{keyVersion:D}:{Convert.ToBase64String(payload)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    /// <summary>Reads the unauthenticated key-version hint for lookup within the verified tenant's keyring.</summary>
    public static Guid ReadKeyVersion(string envelope) => ReadHeader(envelope).KeyVersion;

    public static string Unprotect(string envelope, Guid tenantId, Guid recordId, string fieldPurpose, Guid keyVersion,
        ReadOnlySpan<byte> key)
    {
        var context = CreateContext(tenantId, recordId, fieldPurpose, keyVersion, key);
        var header = ReadHeader(envelope);
        if (header.KeyVersion != keyVersion)
            throw new CryptographicException("Dedicated tenant field key version mismatch.");

        var encoded = envelope.AsSpan(header.PayloadStart);
        byte[] payload;
        try
        {
            payload = Convert.FromBase64String(envelope[header.PayloadStart..]);
        }
        catch (FormatException)
        {
            throw InvalidEnvelope();
        }

        if (payload.Length < HeaderLength || !encoded.SequenceEqual(Convert.ToBase64String(payload)))
            throw InvalidEnvelope();

        var plainBytes = new byte[payload.Length - HeaderLength];
        try
        {
            using var aes = new AesGcm(key, TagLength);
            aes.Decrypt(payload.AsSpan(0, NonceLength), payload.AsSpan(HeaderLength),
                payload.AsSpan(NonceLength, TagLength), plainBytes, context);
            return Utf8.GetString(plainBytes);
        }
        catch (DecoderFallbackException)
        {
            throw InvalidEnvelope();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    private static (Guid KeyVersion, int PayloadStart) ReadHeader(string envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        const int versionLength = 36;
        var separator = EnvelopePrefix.Length + versionLength;
        if (envelope.Length <= separator + 1 || !envelope.StartsWith(EnvelopePrefix, StringComparison.Ordinal)
            || envelope[separator] != ':')
            throw InvalidEnvelope();

        var versionText = envelope.AsSpan(EnvelopePrefix.Length, versionLength);
        if (!Guid.TryParseExact(versionText, "D", out var version) || version == Guid.Empty
            || !versionText.SequenceEqual(version.ToString("D")))
            throw InvalidEnvelope();

        return (version, separator + 1);
    }

    private static byte[] CreateContext(Guid tenantId, Guid recordId, string fieldPurpose, Guid keyVersion,
        ReadOnlySpan<byte> key)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("A tenant ID is required.", nameof(tenantId));
        if (recordId == Guid.Empty)
            throw new ArgumentException("A record ID is required.", nameof(recordId));
        if (keyVersion == Guid.Empty)
            throw new ArgumentException("A key version is required.", nameof(keyVersion));
        if (key.Length != 32)
            throw new ArgumentException("A 256-bit dedicated tenant key is required.", nameof(key));
        if (fieldPurpose is not { Length: >= 3 and <= 128 })
            throw new ArgumentException("Use a canonical module/field purpose.", nameof(fieldPurpose));

        var separator = fieldPurpose.IndexOf('/');
        if (separator <= 0 || separator == fieldPurpose.Length - 1
            || !IsIdentifier(fieldPurpose.AsSpan(0, separator)) || !IsIdentifier(fieldPurpose.AsSpan(separator + 1)))
            throw new ArgumentException("Use a canonical module/field purpose.", nameof(fieldPurpose));

        return Encoding.ASCII.GetBytes($"qimerp:{EnvelopePrefix}{keyVersion:D}:{tenantId:D}:{recordId:D}:{fieldPurpose}");
    }

    private static bool IsIdentifier(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
            if (character is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
                return false;

        return true;
    }

    private static CryptographicException InvalidEnvelope() => new("Invalid dedicated tenant field envelope.");
}
