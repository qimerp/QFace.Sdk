using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QimErp.Shared.Common.Security;
using Xunit;

namespace QimErp.Shared.Common.Tests.Security;

public sealed class AzureTenantFieldKeyWrapperTests
{
    private const string AllowedKey = "https://qimerp-dev-example.vault.azure.net/keys/tenant-kek/abcd0123abcd0123abcd0123abcd0123";

    [Fact]
    public void Missing_provider_leaves_dedicated_key_wrapping_unavailable()
    {
        var host = Host.CreateApplicationBuilder();
        var services = new ServiceCollection().AddTenantFieldKeyWrapper(Configuration(), host.Environment);

        Assert.Empty(services);
    }

    [Theory]
    [InlineData("https://qimerp-dev-example.vault.azure.net/keys/tenant-kek")]
    [InlineData("https://qimerp-dev-example.vault.azure.net.evil.test/keys/tenant-kek/abcd0123abcd0123abcd0123abcd0123")]
    [InlineData("https://qimerp-dev-example.vault.azure.net/keys/tenant-kek/abcd0123abcd0123abcd0123abcd0123?q=1")]
    [InlineData("http://qimerp-dev-example.vault.azure.net/keys/tenant-kek/abcd0123abcd0123abcd0123abcd0123")]
    public void Configuration_rejects_noncanonical_and_unversioned_Azure_addresses(string uri)
    {
        var host = Host.CreateApplicationBuilder();
        var config = Configuration(("TenantFieldKeys:AzureKeyUri", uri));

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddTenantFieldKeyWrapper(config, host.Environment));
    }

    [Fact]
    public void Historical_key_allowlist_cannot_change_vault_or_key_name()
    {
        var host = Host.CreateApplicationBuilder();
        var config = Configuration(("TenantFieldKeys:AzureKeyUri", AllowedKey),
            ("TenantFieldKeys:AzurePreviousKeyUris:0", AllowedKey.Replace("tenant-kek", "other-kek")));

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddTenantFieldKeyWrapper(config, host.Environment));
    }

    [Fact]
    public void Azure_CLI_credentials_are_available_only_in_Development()
    {
        var host = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        var config = Configuration(("TenantFieldKeys:AzureKeyUri", AllowedKey), ("TenantFieldKeys:UseAzureCliCredential", "true"));

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddTenantFieldKeyWrapper(config, host.Environment));
    }

    [Fact]
    public async Task Unwrap_rejects_unapproved_key_version_before_Azure_call()
    {
        var host = Host.CreateApplicationBuilder();
        var config = Configuration(("TenantFieldKeys:AzureKeyUri", AllowedKey));
        using var services = new ServiceCollection().AddTenantFieldKeyWrapper(config, host.Environment).BuildServiceProvider();
        var wrapper = services.GetRequiredService<ITenantFieldKeyWrapper>();
        var unapproved = AllowedKey.Replace("abcd0123", "1234abcd");

        await Assert.ThrowsAsync<CryptographicException>(async () =>
        {
            _ = await wrapper.UnwrapAsync(new(unapproved, new byte[256]), CancellationToken.None);
        });
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value))).Build();
}
