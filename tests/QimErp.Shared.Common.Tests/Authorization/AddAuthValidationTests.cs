using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using QimErp.Shared.Common.Extensions;
using QimErp.Shared.Common.Security;
using Xunit;

namespace QimErp.Shared.Common.Tests.Authorization;

public sealed class AddAuthValidationTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string Issuer = "https://qimerp.com";
    private const string Audience = "https://qimerp.com";

    private static IConfiguration BuildConfig(string? secret = Secret, string? issuer = Issuer, string? audience = Audience) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = secret,
                ["Jwt:Issuer"] = issuer,
                ["Jwt:Audience"] = audience,
                ["Jwt:ExpirationMinutes"] = "60"
            })
            .Build();

    [Theory(DisplayName = "AddAuth succeeds in ConfigureServices with empty secret/issuer/audience and fails closed lazily when JwtBearerOptions is resolved")]
    [InlineData("", Issuer, Audience)]
    [InlineData(Secret, "", Audience)]
    [InlineData(Secret, Issuer, "")]
    public void AddAuth_allows_configure_services_and_fails_closed_when_jwt_bearer_is_resolved(
        string secret, string issuer, string audience)
    {
        var services = new ServiceCollection();
        services.AddLogging();

        var register = () => services.AddAuth(BuildConfig(secret, issuer, audience));
        register.Should().NotThrow("CLI tools, EF design-time, and test hosts build DI before JwtBearer runs");

        using var provider = services.BuildServiceProvider();
        var resolveBearer = () => provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        resolveBearer.Should().Throw<InvalidOperationException>();
    }

    [Theory(DisplayName = "JwtSecretGuard enforces non-empty Issuer and Audience outside Development/Test")]
    [InlineData("Production", "", Audience)]
    [InlineData("Production", Issuer, "")]
    [InlineData("Staging", "", Audience)]
    [InlineData("Staging", Issuer, "")]
    public void JwtSecretGuard_rejects_missing_issuer_or_audience_outside_dev_and_test(
        string environmentName, string issuer, string audience)
    {
        var config = BuildConfig(Secret, issuer, audience);
        var act = () => JwtSecretGuard.Ensure(config, new StubHostEnvironment(environmentName));

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory(DisplayName = "JwtSecretGuard permits empty settings in Development/Test/Testing and valid settings in Production")]
    [InlineData("Development", "", "", "")]
    [InlineData("Test", "", "", "")]
    [InlineData("Testing", "", "", "")]
    [InlineData("Production", Secret, Issuer, Audience)]
    public void JwtSecretGuard_allows_dev_test_or_valid_production_config(
        string environmentName, string secret, string issuer, string audience)
    {
        var config = BuildConfig(secret, issuer, audience);
        var act = () => JwtSecretGuard.Ensure(config, new StubHostEnvironment(environmentName));

        act.Should().NotThrow();
    }

    [Fact(DisplayName = "AddAuth enforces strict Issuer, Audience, RequireSignedTokens, and HS256 algorithm")]
    public void AddAuth_configures_strict_token_validation_parameters()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuth(BuildConfig());
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var tvp = options.TokenValidationParameters;

        tvp.ValidateIssuer.Should().BeTrue();
        tvp.ValidIssuer.Should().Be(Issuer);
        tvp.ValidateAudience.Should().BeTrue();
        tvp.ValidAudience.Should().Be(Audience);
        tvp.ValidateIssuerSigningKey.Should().BeTrue();
        tvp.RequireSignedTokens.Should().BeTrue();
        tvp.ValidAlgorithms.Should().BeEquivalentTo([SecurityAlgorithms.HmacSha256]);

        var handler = new JwtSecurityTokenHandler();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret));

        var validToken = handler.WriteToken(new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: [new Claim(ClaimTypes.NameIdentifier, "u-1")],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));

        handler.ValidateToken(validToken, tvp, out _).Should().NotBeNull();

        var hs512Token = handler.WriteToken(new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: [new Claim(ClaimTypes.NameIdentifier, "u-1")],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha512)));

        var validateWrongAlg = () => handler.ValidateToken(hs512Token, tvp, out _);
        validateWrongAlg.Should().Throw<SecurityTokenException>();

        var wrongIssuerToken = handler.WriteToken(new JwtSecurityToken(
            issuer: "https://evil.example",
            audience: Audience,
            claims: [new Claim(ClaimTypes.NameIdentifier, "u-1")],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));

        var validateWrongIssuer = () => handler.ValidateToken(wrongIssuerToken, tvp, out _);
        validateWrongIssuer.Should().Throw<SecurityTokenInvalidIssuerException>();
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "TestApp";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
