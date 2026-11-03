using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using QimErp.Shared.Common.Filters;
using QimErp.Shared.Common.Options;
using Xunit;

namespace QimErp.Shared.Common.Tests.Filters;

public class InternalApiSignedTenantFilterTests
{
    private const string Key = "shared-key";
    private const string Path = "/internal/employees/11111111-1111-1111-1111-111111111111/sync-projection";
    private static readonly DateTimeOffset Now = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ValidSignature_ExposesVerifiedTenant()
    {
        var (result, ctx, nextCalled) = await Run(Signed("tenant-a", Now), allowLegacy: false);

        nextCalled.Should().BeTrue();
        result.Should().NotBeOfType<UnauthorizedHttpResult>();
        ctx.GetVerifiedServiceTenant().Should().Be("tenant-a");
    }

    [Fact]
    public async Task TamperedTenant_IsRejected()
    {
        var (result, ctx, nextCalled) = await Run(Signed("tenant-a", Now, headerTenant: "tenant-b"), allowLegacy: true);

        nextCalled.Should().BeFalse();
        result.Should().BeOfType<UnauthorizedHttpResult>();
        ctx.GetVerifiedServiceTenant().Should().BeNull();
    }

    [Fact]
    public async Task ExpiredSignature_IsRejected()
    {
        var (result, _, nextCalled) = await Run(Signed("tenant-a", Now.AddMinutes(-10)), allowLegacy: true);

        nextCalled.Should().BeFalse();
        result.Should().BeOfType<UnauthorizedHttpResult>();
    }

    [Fact]
    public async Task WrongKey_IsRejected()
    {
        var (result, _, nextCalled) = await Run(Signed("tenant-a", Now, key: "other-key"), allowLegacy: true);

        nextCalled.Should().BeFalse();
        result.Should().BeOfType<UnauthorizedHttpResult>();
    }

    [Fact]
    public async Task DifferentRoute_IsRejected()
    {
        var (result, _, nextCalled) = await Run(Signed("tenant-a", Now, path: "/internal/employees/other/sync-projection"), allowLegacy: true);

        nextCalled.Should().BeFalse();
        result.Should().BeOfType<UnauthorizedHttpResult>();
    }

    [Fact]
    public async Task Unsigned_PassesWithoutVerifiedTenant_WhenLegacyAllowed()
    {
        var (_, ctx, nextCalled) = await Run(new DefaultHttpContext(), allowLegacy: true);

        nextCalled.Should().BeTrue();
        ctx.GetVerifiedServiceTenant().Should().BeNull();
    }

    [Fact]
    public async Task Unsigned_IsRejected_WhenLegacyDisallowed()
    {
        var (result, _, nextCalled) = await Run(new DefaultHttpContext(), allowLegacy: false);

        nextCalled.Should().BeFalse();
        result.Should().BeOfType<UnauthorizedHttpResult>();
    }

    private static DefaultHttpContext Signed(
        string tenant, DateTimeOffset at, string? headerTenant = null, string key = Key, string path = Path)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers[InternalServiceSignature.TenantHeader] = headerTenant ?? tenant;
        http.Request.Headers[InternalServiceSignature.TimestampHeader] = at.ToUnixTimeSeconds().ToString();
        http.Request.Headers[InternalServiceSignature.SignatureHeader] =
            InternalServiceSignature.Sign(key, tenant, "GET", path, at);
        return http;
    }

    private static async Task<(object? Result, HttpContext Ctx, bool NextCalled)> Run(DefaultHttpContext http, bool allowLegacy)
    {
        http.Request.Method = "GET";
        http.Request.Path = Path;
        var filter = new InternalApiSignedTenantFilter(
            Microsoft.Extensions.Options.Options.Create(new InternalApiOptions
            {
                ExpectedApiKey = Key,
                AllowLegacyTenantQuery = allowLegacy
            }),
            new FixedTime(Now));
        var called = false;
        var result = await filter.InvokeAsync(EndpointFilterInvocationContext.Create(http), _ =>
        {
            called = true;
            return ValueTask.FromResult<object?>(Results.Ok());
        });
        return (result, http, called);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
