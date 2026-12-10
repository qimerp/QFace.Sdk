namespace QimErp.Shared.Common.Security;

public interface ITenantFieldKeyWrapper
{
    ValueTask<WrappedTenantFieldKey> WrapAsync(ReadOnlyMemory<byte> key, CancellationToken cancellationToken);

    ValueTask<byte[]> UnwrapAsync(WrappedTenantFieldKey wrapped, CancellationToken cancellationToken);
}

public sealed record WrappedTenantFieldKey(string VersionedKeyUri, byte[] Ciphertext);
