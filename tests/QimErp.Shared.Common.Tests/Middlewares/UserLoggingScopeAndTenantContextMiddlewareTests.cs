using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using QimErp.Shared.Common.Middlewares;
using QimErp.Shared.Common.Services.Auth;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Tests.Logging;
using Xunit;

namespace QimErp.Shared.Common.Tests.Middlewares;

public sealed class UserLoggingScopeAndTenantContextMiddlewareTests
{
    [Fact(DisplayName = "UserLoggingScopeMiddleware keeps logging scope active across async boundaries")]
    public async Task User_logging_scope_remains_active_across_await()
    {
        var sink = new LogSink();
        var innerLogger = sink.Logger("Downstream");
        var user = new Mock<ICurrentUserService>();
        user.Setup(u => u.GetTenantId()).Returns("tenant-async");
        user.Setup(u => u.GetUserId()).Returns("user-async");
        user.Setup(u => u.GetCorrelationId()).Returns("corr-async");

        var middleware = new UserLoggingScopeMiddleware(async _ =>
        {
            await Task.Delay(10);
            innerLogger.LogInformation("After async yield");
        }, sink.Factory);

        await middleware.InvokeAsync(new DefaultHttpContext(), user.Object);
        innerLogger.LogInformation("After middleware completes");

        sink.Entries.Single(e => e.Message == "After async yield").Scopes.Should()
            .Contain("TenantId=tenant-async")
            .And.Contain("UserId=user-async");
        sink.Entries.Single(e => e.Message == "After middleware completes").Scopes.Should().BeEmpty();
    }

    [Fact(DisplayName = "TenantContextMiddleware sets normalized tenant during request and clears it on completion")]
    public async Task Tenant_context_is_set_and_cleared_after_request()
    {
        var tenantContext = new TenantContext();
        var rawTenant = Guid.NewGuid().ToString("D").ToUpperInvariant();
        var user = new Mock<ICurrentUserService>();
        user.Setup(u => u.GetTenantId()).Returns(rawTenant);

        string? observedTenant = null;
        var middleware = new TenantContextMiddleware(async _ =>
        {
            await Task.Yield();
            observedTenant = tenantContext.TenantId;
        });

        await middleware.InvokeAsync(new DefaultHttpContext(), tenantContext, user.Object);

        observedTenant.Should().Be(rawTenant.ToLowerInvariant());
        tenantContext.TenantId.Should().BeNull("ambient tenant must be cleared after request completes");
    }

    [Fact(DisplayName = "TenantContextMiddleware clears ambient tenant even when downstream throws")]
    public async Task Tenant_context_is_cleared_when_downstream_throws()
    {
        var tenantContext = new TenantContext();
        var user = new Mock<ICurrentUserService>();
        user.Setup(u => u.GetTenantId()).Returns("tenant-throws");

        string? observedTenant = null;
        var middleware = new TenantContextMiddleware(_ =>
        {
            observedTenant = tenantContext.TenantId;
            throw new InvalidOperationException("boom");
        });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => middleware.InvokeAsync(new DefaultHttpContext(), tenantContext, user.Object));

        observedTenant.Should().Be("tenant-throws");
        tenantContext.TenantId.Should().BeNull("ambient tenant must be cleared in finally");
    }
}
