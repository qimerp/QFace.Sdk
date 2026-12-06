using System.Security.Cryptography;
using Azure.Core;
using Azure.Identity;
using Azure.Security.KeyVault.Keys.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace QimErp.Shared.Common.Security;

public static class TenantFieldKeyWrapperRegistration
{
    public static IServiceCollection AddTenantFieldKeyWrapper(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection("TenantFieldKeys");
        if (section["AzureKeyUri"] is not { Length: > 0 } keyUri)
            return services;

        var useAzureCli = section.GetValue<bool>("UseAzureCliCredential");
        if (useAzureCli && !environment.IsDevelopment())
            throw new InvalidOperationException("Azure CLI key access is allowed only in Development.");

        var previous = section.GetSection("AzurePreviousKeyUris").Get<string[]>() ?? [];
        TokenCredential credential = useAzureCli ? new AzureCliCredential() : new EnvironmentCredential();
        var wrapper = new AzureTenantFieldKeyWrapper(keyUri, previous, credential);
        services.TryAddSingleton<ITenantFieldKeyWrapper>(wrapper);
        return services;
    }
}

internal sealed class AzureTenantFieldKeyWrapper : ITenantFieldKeyWrapper
{
    private static readonly KeyWrapAlgorithm Algorithm = KeyWrapAlgorithm.RsaOaep256;
    private readonly string activeKeyUri;
    private readonly Dictionary<string, CryptographyClient> allowedKeys = new(StringComparer.Ordinal);

    public AzureTenantFieldKeyWrapper(string activeKeyUri, IEnumerable<string> previousKeyUris, TokenCredential credential)
    {
        var active = RequireVersionedAzureKeyUri(activeKeyUri);
        this.activeKeyUri = active.AbsoluteUri;
        var keyPrefix = active.AbsoluteUri[..(active.AbsoluteUri.LastIndexOf('/') + 1)];

        foreach (var address in previousKeyUris.Prepend(this.activeKeyUri))
        {
            var uri = RequireVersionedAzureKeyUri(address);
            if (!uri.AbsoluteUri.StartsWith(keyPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException("Historical tenant key versions must belong to the configured vault key.");
            allowedKeys.TryAdd(uri.AbsoluteUri, new CryptographyClient(uri, credential));
        }
    }

    public async ValueTask<WrappedTenantFieldKey> WrapAsync(ReadOnlyMemory<byte> key, CancellationToken cancellationToken)
    {
        if (key.Length != 32)
            throw new ArgumentException("A 256-bit tenant field key is required.", nameof(key));

        var workingKey = key.ToArray();
        try
        {
            var response = await allowedKeys[activeKeyUri].WrapKeyAsync(Algorithm, workingKey, cancellationToken);
            if (!string.Equals(response.KeyId, activeKeyUri, StringComparison.Ordinal) || response.Algorithm != Algorithm
                || response.EncryptedKey is not { Length: >= 256 and <= 512 })
                throw new CryptographicException("Azure Key Vault did not return the expected wrapped tenant key.");

            return new WrappedTenantFieldKey(activeKeyUri, response.EncryptedKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(workingKey);
        }
    }

    public async ValueTask<byte[]> UnwrapAsync(WrappedTenantFieldKey wrapped, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(wrapped);
        if (wrapped.Ciphertext is not { Length: >= 256 and <= 512 } || string.IsNullOrEmpty(wrapped.VersionedKeyUri)
            || !allowedKeys.TryGetValue(wrapped.VersionedKeyUri, out var client))
            throw new CryptographicException("The wrapped tenant key references an unapproved key version.");

        var response = await client.UnwrapKeyAsync(Algorithm, wrapped.Ciphertext, cancellationToken);
        if (string.Equals(response.KeyId, wrapped.VersionedKeyUri, StringComparison.Ordinal) && response.Algorithm == Algorithm
            && response.Key is { Length: 32 } key)
            return key;

        if (response.Key is { } unexpected)
            CryptographicOperations.ZeroMemory(unexpected);
        throw new CryptographicException("Azure Key Vault did not return the expected tenant key.");
    }

    private static Uri RequireVersionedAzureKeyUri(string address)
    {
        const string vaultSuffix = ".vault.azure.net";
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || uri.Port != 443 || uri.UserInfo.Length > 0 || uri.Fragment.Length > 0 || uri.Query.Length > 0
            || !uri.Host.EndsWith(vaultSuffix, StringComparison.Ordinal) || uri.Host[..^vaultSuffix.Length].Contains('.')
            || !string.Equals(uri.AbsoluteUri, address, StringComparison.Ordinal))
            throw new InvalidOperationException("Configure an exact, versioned Azure Key Vault key URI.");

        var parts = uri.AbsolutePath.Split('/');
        if (parts.Length != 4 || parts[1] != "keys" || parts[2].Length is < 1 or > 127
            || parts[2].Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-') || parts[3].Length != 32
            || parts[3].Any(c => c is not (>= 'a' and <= 'f' or >= '0' and <= '9')))
            throw new InvalidOperationException("Configure an exact, versioned Azure Key Vault key URI.");

        return uri;
    }
}
