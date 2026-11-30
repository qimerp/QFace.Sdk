using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QFace.Sdk.RedisCache.Services;
using QimErp.Shared.Common.Events;

namespace QimErp.Shared.Common.Activities.Inventory;

public sealed class PosCustomerProtectedStore(IGlobalRedisCacheService cache, IConfiguration configuration)
{
    private const string KeySetting = "PosCustomerHandoff:KeyBase64";
    private const int NonceBytes = 12;
    private const int TagBytes = 16;
    private const int HeaderBytes = 1 + NonceBytes + TagBytes;
    private const int ExpiryBytes = sizeof(long);
    private const int MaxPayloadBytes = 32_768;
    private const byte FormatVersion = 1;
    private static readonly TimeSpan IntakeTtl = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ProjectionTtl = TimeSpan.FromHours(1);
    private readonly byte[] key = ReadKey(configuration);

    public Task<bool> StageIntakeAsync(PosCustomerIntakeRequest request, PosCustomerIntakePayload payload) =>
        StageAsync(IntakeBinding(request), payload, IntakeTtl);

    public Task<PosCustomerIntakePayload?> ReadIntakeAsync(PosCustomerIntakeRequest request) =>
        ReadAsync<PosCustomerIntakePayload>(IntakeBinding(request));

    public Task<bool> StageProjectionAsync(ScopedCustomerProjectionRequest request, CustomerChangedEvent payload)
    {
        var binding = ProjectionBinding(request);
        ValidateProjection(request, payload);
        return StageAsync(binding, payload, ProjectionTtl);
    }

    public async Task<CustomerChangedEvent?> ReadProjectionAsync(ScopedCustomerProjectionRequest request)
    {
        var payload = await ReadAsync<CustomerChangedEvent>(ProjectionBinding(request));
        if (payload is not null)
            ValidateProjection(request, payload);

        return payload;
    }

    public Task<bool> StageSaleAsync(PosSaleActivityRequest request, PosSaleActivityPayload payload) =>
        StageAsync(SaleBinding(request), payload, ProjectionTtl);

    public Task<PosSaleActivityPayload?> ReadSaleAsync(PosSaleActivityRequest request) =>
        ReadAsync<PosSaleActivityPayload>(SaleBinding(request));

    public Task<bool> StageRefundAsync(PosRefundActivityRequest request, PosRefundActivityPayload payload) =>
        StageAsync(RefundBinding(request), payload, ProjectionTtl);

    public Task<PosRefundActivityPayload?> ReadRefundAsync(PosRefundActivityRequest request) =>
        ReadAsync<PosRefundActivityPayload>(RefundBinding(request));

    private async Task<bool> StageAsync<T>(Binding binding, T payload, TimeSpan ttl) where T : class
    {
        ArgumentNullException.ThrowIfNull(payload);
        var serialized = JsonSerializer.SerializeToUtf8Bytes(payload);
        try
        {
            if (serialized.Length > MaxPayloadBytes)
                throw new InvalidOperationException("The protected customer payload exceeds the size limit.");

            var envelope = Encrypt(serialized, binding, DateTimeOffset.UtcNow.Add(ttl).ToUnixTimeSeconds());
            return await cache.SetIfNotExistsAsync(binding.Key, Convert.ToBase64String(envelope), ttl);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(serialized);
        }
    }

    private async Task<T?> ReadAsync<T>(Binding binding) where T : class
    {
        var encoded = await cache.GetAsync<string>(binding.Key);
        if (encoded is null)
            return null;

        if (encoded.Length > (HeaderBytes + ExpiryBytes + MaxPayloadBytes + 2) / 3 * 4)
            throw new CryptographicException("The protected customer payload is invalid.");

        var envelope = Convert.FromBase64String(encoded);
        if (envelope.Length < HeaderBytes + ExpiryBytes
            || envelope.Length > HeaderBytes + ExpiryBytes + MaxPayloadBytes
            || envelope[0] != FormatVersion)
            throw new CryptographicException("The protected customer payload is invalid.");

        return Decrypt<T>(envelope, binding);
    }

    private byte[] Encrypt(byte[] serialized, Binding binding, long expiresAt)
    {
        var plaintext = new byte[ExpiryBytes + serialized.Length];
        try
        {
            BinaryPrimitives.WriteInt64LittleEndian(plaintext, expiresAt);
            serialized.CopyTo(plaintext, ExpiryBytes);
            var envelope = new byte[HeaderBytes + plaintext.Length];
            envelope[0] = FormatVersion;
            var nonce = envelope.AsSpan(1, NonceBytes);
            RandomNumberGenerator.Fill(nonce);
            using var cipher = new AesGcm(key, TagBytes);
            cipher.Encrypt(nonce, plaintext, envelope.AsSpan(HeaderBytes),
                envelope.AsSpan(1 + NonceBytes, TagBytes), binding.AssociatedData);
            return envelope;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private T? Decrypt<T>(byte[] envelope, Binding binding) where T : class
    {
        var plaintext = new byte[envelope.Length - HeaderBytes];
        try
        {
            using var cipher = new AesGcm(key, TagBytes);
            cipher.Decrypt(envelope.AsSpan(1, NonceBytes), envelope.AsSpan(HeaderBytes),
                envelope.AsSpan(1 + NonceBytes, TagBytes), plaintext, binding.AssociatedData);
            if (BinaryPrimitives.ReadInt64LittleEndian(plaintext) <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                return null;

            return JsonSerializer.Deserialize<T>(plaintext.AsSpan(ExpiryBytes))
                ?? throw new CryptographicException("The protected customer payload is invalid.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static Binding IntakeBinding(PosCustomerIntakeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireIds(request.TenantId, request.CompanyId, request.SessionId, request.ActorId, request.RequestId, request.PayloadId);
        return Bind(request.TenantId, "intake", request.PayloadId,
            $"{request.CompanyId:N}:{request.SessionId:N}:{request.ActorId:N}:{request.RequestId:N}");
    }

    private static Binding ProjectionBinding(ScopedCustomerProjectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireIds(request.TenantId, request.CompanyId, request.CustomerId, request.PayloadId);
        ArgumentOutOfRangeException.ThrowIfNegative(request.SourceVersion);
        return Bind(request.TenantId, "projection", request.PayloadId,
            FormattableString.Invariant($"{request.CompanyId:N}:{request.CustomerId:N}:{request.SourceVersion}"));
    }

    private static Binding SaleBinding(PosSaleActivityRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireIds(request.TenantId, request.CompanyId, request.SaleId, request.CustomerId, request.PayloadId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.SourceVersion);
        return Bind(request.TenantId, "sale", request.PayloadId,
            FormattableString.Invariant($"{request.CompanyId:N}:{request.SaleId:N}:{request.CustomerId:N}:{request.SourceVersion}"));
    }

    private static Binding RefundBinding(PosRefundActivityRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireIds(request.TenantId, request.CompanyId, request.SaleId, request.CustomerId, request.RefundId, request.PayloadId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.SourceVersion);
        return Bind(request.TenantId, "refund", request.PayloadId,
            FormattableString.Invariant($"{request.CompanyId:N}:{request.SaleId:N}:{request.CustomerId:N}:{request.RefundId:N}:{request.SourceVersion}"));
    }

    private static Binding Bind(Guid tenantId, string purpose, Guid payloadId, string scope)
    {
        var storageKey = $"qimerp:pos-customer:v1:{tenantId:N}:{purpose}:{payloadId:N}";
        return new(storageKey, Encoding.UTF8.GetBytes($"{storageKey}:{scope}"));
    }

    private static void ValidateProjection(ScopedCustomerProjectionRequest request, CustomerChangedEvent payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.CustomerId != request.CustomerId
            || !Guid.TryParse(payload.TenantId, out var tenantId)
            || tenantId != request.TenantId)
            throw new CryptographicException("The protected customer projection does not match its scope.");
    }

    private static void RequireIds(params Guid[] ids)
    {
        if (ids.Contains(Guid.Empty))
            throw new ArgumentException("All protected customer handoff identifiers must be set.");
    }

    private static byte[] ReadKey(IConfiguration configuration)
    {
        var encoded = configuration[KeySetting];
        if (string.IsNullOrWhiteSpace(encoded))
            throw new InvalidOperationException($"A 32-byte Base64 key is required in {KeySetting}.");

        Span<byte> decoded = stackalloc byte[32];
        try
        {
            if (!Convert.TryFromBase64String(encoded, decoded, out var written) || written != decoded.Length)
                throw new InvalidOperationException($"A 32-byte Base64 key is required in {KeySetting}.");

            return decoded.ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(decoded);
        }
    }

    private sealed record Binding(string Key, byte[] AssociatedData);
}
