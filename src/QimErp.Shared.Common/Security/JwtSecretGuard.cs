using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Hosting;

namespace QimErp.Shared.Common.Security;

/// <summary>Outside Development and Test, Jwt:Secret must come from a non-JSON source, be at least 32 bytes and not be a committed value.</summary>
public static class JwtSecretGuard
{
    public const string SecretKey = "Jwt:Secret";
    public const string IssuerKey = "Jwt:Issuer";
    public const string AudienceKey = "Jwt:Audience";
    public const int MinSecretBytes = 32;
    public const string TestEnvironment = "Test";

    // SHA-256 of committed Jwt:Secret values; add a hash whenever one is committed.
    private static readonly byte[][] CommittedSecretHashes =
    [
        Convert.FromHexString("6bb8e66e9fb6e9c6ffdee13e3ea17cbdf069066d8b7cf10524a057489cde17f9"),
        Convert.FromHexString("1652fe9a060e38a4d91561243c4251f58018d393d46730150d42d5b593b135c6"),
    ];

    public static void Ensure(IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsDevelopment()
            || string.Equals(environment.EnvironmentName, TestEnvironment, StringComparison.OrdinalIgnoreCase)
            || string.Equals(environment.EnvironmentName, "Testing", StringComparison.OrdinalIgnoreCase))
            return;

        if (configuration is not IConfigurationRoot root)
            throw Rejected();

        var provider = root.Providers.Reverse().FirstOrDefault(p => p.TryGet(SecretKey, out _));
        string? value = null;
        provider?.TryGet(SecretKey, out value);

        if (provider is null or JsonConfigurationProvider
            || string.IsNullOrEmpty(value)
            || Encoding.UTF8.GetByteCount(value) < MinSecretBytes
            || IsCommittedValue(value))
            throw Rejected();

        if (string.IsNullOrWhiteSpace(configuration[IssuerKey]))
            throw new InvalidOperationException($"{IssuerKey} must be configured outside Development and Test.");

        if (string.IsNullOrWhiteSpace(configuration[AudienceKey]))
            throw new InvalidOperationException($"{AudienceKey} must be configured outside Development and Test.");
    }

    private static bool IsCommittedValue(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return CommittedSecretHashes.Any(known => CryptographicOperations.FixedTimeEquals(hash, known));
    }

    private static InvalidOperationException Rejected() =>
        new($"{SecretKey} must be set from the environment, be at least {MinSecretBytes} bytes and not be a committed value");
}

internal sealed class JwtSecretGuardStartupFilter(IConfiguration configuration, IHostEnvironment environment) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        JwtSecretGuard.Ensure(configuration, environment);
        return next;
    }
}
