using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Moq;
using MsOptions = Microsoft.Extensions.Options.Options;
using QimErp.Shared.Common.Authorization;
using QimErp.Shared.Common.Services.Auth;
using Xunit;

namespace QimErp.Shared.Common.Tests.Authorization;

public sealed class PermissionAuthorizationTests
{
    private const string CourseView = "learning.course.view";
    private const string CourseManage = "learning.course.manage";

    private static IConfiguration Configuration(bool? enforce) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(enforce is null
                ? []
                : new Dictionary<string, string?> { ["Security:EnforcePermissions"] = enforce.Value.ToString() })
            .Build();

    private static ICurrentUserService UserWith(params string[] permissions)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "user-001") };
        claims.AddRange(permissions.Select(p => new Claim("permissions", p)));

        var accessor = new StubHttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
            }
        };

        return new UserContextService(accessor, NullLogger<UserContextService>.Instance);
    }

    private static ICurrentUserService UserGranting(params string[] permissions)
    {
        var stub = new Mock<ICurrentUserService>();
        stub.Setup(user => user.GetPermissions()).Returns(permissions);
        return stub.Object;
    }

    private static IHostEnvironment EnvironmentNamed(string name) => new StubHostEnvironment(name);

    private static AuthorizationHandlerContext ContextFor(PermissionRequirement requirement) =>
        new([requirement], new ClaimsPrincipal(new ClaimsIdentity([], "TestAuth")), resource: null);

    [Fact(DisplayName = "Caller holding the permission succeeds while enforcement is on")]
    public async Task Caller_with_permission_succeeds()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(CourseView), Configuration(enforce: true), NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement(CourseView));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact(DisplayName = "Caller lacking the permission fails while enforcement is on")]
    public async Task Caller_without_permission_fails()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(CourseView), Configuration(enforce: true), NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Theory(DisplayName = "Enforcement disabled succeeds with warning only in Development/Testing environments")]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("Test")]
    public async Task Enforcement_disabled_in_dev_or_test_succeeds_with_warning(string environmentName)
    {
        var logger = new CapturingLogger<PermissionAuthorizationHandler>();
        var handler = new PermissionAuthorizationHandler(
            UserWith(), Configuration(enforce: false), logger, EnvironmentNamed(environmentName));
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
        logger.Warnings.Should().ContainSingle().Which.Should().Contain(CourseManage);
    }

    [Theory(DisplayName = "Enforcement disabled is disallowed outside Development/Testing environments")]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Enforcement_disabled_outside_dev_or_test_fails_closed(string environmentName)
    {
        var logger = new CapturingLogger<PermissionAuthorizationHandler>();
        var handler = new PermissionAuthorizationHandler(
            UserWith(), Configuration(enforce: false), logger, EnvironmentNamed(environmentName));
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
        logger.Errors.Should().ContainSingle().Which.Should().Contain(PermissionAuthorizationHandler.EnforcementConfigurationKey);
    }

    [Fact(DisplayName = "Enforcement disabled fails closed when host environment is unavailable")]
    public async Task Enforcement_disabled_without_environment_fails_closed()
    {
        var logger = new CapturingLogger<PermissionAuthorizationHandler>();
        var handler = new PermissionAuthorizationHandler(UserWith(), Configuration(enforce: false), logger);
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
        logger.Errors.Should().ContainSingle();
    }

    [Fact(DisplayName = "Enforcement defaults to enabled (fail closed) when the setting is absent")]
    public async Task Enforcement_defaults_to_enabled()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(), Configuration(enforce: null), NullLogger<PermissionAuthorizationHandler>.Instance, EnvironmentNamed("Development"));
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact(DisplayName = "Multiple codes are any-of, not all-of")]
    public async Task Multiple_codes_are_any_of()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(CourseManage), Configuration(enforce: true), NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement($"{CourseView}|{CourseManage}"));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact(DisplayName = "Wildcard satisfies a permission the caller does not hold explicitly")]
    public async Task Wildcard_satisfies_unheld_permission()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(PermissionAuthorizationHandler.WildcardCode), Configuration(enforce: true), NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact(DisplayName = "Wildcard satisfies a multi code any-of requirement")]
    public async Task Wildcard_satisfies_multi_code_requirement()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(PermissionAuthorizationHandler.WildcardCode), Configuration(enforce: true), NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement($"{CourseView}|{CourseManage}"));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact(DisplayName = "Caller without the wildcard and without the code is denied")]
    public async Task Caller_without_wildcard_or_code_is_denied()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(CourseView, "learning.enrollment.view"),
            Configuration(enforce: true),
            NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact(DisplayName = "Empty permission list is denied while enforcement is on")]
    public async Task Empty_permission_list_is_denied()
    {
        var handler = new PermissionAuthorizationHandler(
            UserWith(), Configuration(enforce: true), NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Theory(DisplayName = "Only the exact token * is a wildcard; no globbing, no padding")]
    [InlineData("learning.*")]
    [InlineData("learning.course.*")]
    [InlineData("*.view")]
    [InlineData("**")]
    [InlineData(" * ")]
    [InlineData("*.*")]
    public async Task Partial_wildcards_are_denied(string granted)
    {
        var handler = new PermissionAuthorizationHandler(
            UserGranting(granted), Configuration(enforce: true), NullLogger<PermissionAuthorizationHandler>.Instance);
        var context = ContextFor(new PermissionRequirement(CourseManage));

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact(DisplayName = "Policy provider materialises perm: policies on demand")]
    public async Task Provider_materialises_permission_policy()
    {
        var provider = new PermissionPolicyProvider(MsOptions.Create(new AuthorizationOptions()));

        var policy = await provider.GetPolicyAsync(PermissionPolicyProvider.PolicyNameFor([CourseView, CourseManage]));

        policy.Should().NotBeNull();
        policy!.Requirements.OfType<PermissionRequirement>().Should().ContainSingle()
            .Which.Codes.Should().BeEquivalentTo(CourseView, CourseManage);
    }

    [Fact(DisplayName = "Policy provider defers to the default provider for non-permission policy names")]
    public async Task Provider_defers_to_default_provider()
    {
        var options = new AuthorizationOptions();
        options.AddPolicy("ExistingPolicy", builder => builder.RequireRole("Admin"));
        var provider = new PermissionPolicyProvider(MsOptions.Create(options));

        var known = await provider.GetPolicyAsync("ExistingPolicy");
        var unknown = await provider.GetPolicyAsync("NeverRegistered");

        known.Should().NotBeNull();
        known!.Requirements.OfType<PermissionRequirement>().Should().BeEmpty();
        known.Requirements.OfType<RolesAuthorizationRequirement>().Should().ContainSingle();
        unknown.Should().BeNull();
    }

    [Fact(DisplayName = "GetPermissions returns empty rather than null when the claim is absent")]
    public void GetPermissions_returns_empty_when_claim_absent()
    {
        var permissions = UserWith().GetPermissions();

        permissions.Should().NotBeNull();
        permissions.Should().BeEmpty();
    }

    [Fact(DisplayName = "GetPermissions reads space-separated and JSON-array claims without splitting on commas")]
    public void GetPermissions_reads_space_and_json_array_without_comma_splitting()
    {
        var spaceAccessor = new StubHttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("permissions", $"{CourseView} {CourseManage}")], "TestAuth"))
            }
        };
        new UserContextService(spaceAccessor, NullLogger<UserContextService>.Instance)
            .GetPermissions().Should().BeEquivalentTo(CourseView, CourseManage);

        var jsonAccessor = new StubHttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("permissions", $"""["{CourseView}","{CourseManage}"]""")], "TestAuth"))
            }
        };
        new UserContextService(jsonAccessor, NullLogger<UserContextService>.Instance)
            .GetPermissions().Should().BeEquivalentTo(CourseView, CourseManage);

        var commaAccessor = new StubHttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("permissions", $"{CourseView},{CourseManage}")], "TestAuth"))
            }
        };
        new UserContextService(commaAccessor, NullLogger<UserContextService>.Instance)
            .GetPermissions().Should().Equal($"{CourseView},{CourseManage}");
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "TestApp";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class StubHttpContextAccessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Warnings { get; } = [];
        public List<string> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
                Warnings.Add(formatter(state, exception));
            else if (logLevel == LogLevel.Error)
                Errors.Add(formatter(state, exception));
        }
    }
}
