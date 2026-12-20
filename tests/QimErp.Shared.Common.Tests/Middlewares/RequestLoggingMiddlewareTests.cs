using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using QimErp.Shared.Common.Filters;
using QimErp.Shared.Common.Middlewares;
using QimErp.Shared.Common.Tests.Logging;
using Xunit;

namespace QimErp.Shared.Common.Tests.Middlewares;

public sealed class RequestLoggingMiddlewareTests
{
    [Fact]
    public void BindRequestLoggingOptions_UnionsConfiguredSensitiveHeadersWithBuiltInDefaults()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Logging:RequestLogging:SensitiveHeaders:0"] = "Authorization",
                ["Logging:RequestLogging:SensitiveHeaders:1"] = "X-Document-Token",
            })
            .Build();

        var options = RequestLoggingMiddlewareExtensions.BindRequestLoggingOptions(configuration);

        options.SensitiveHeaders.Should().Contain(
        [
            "Authorization",
            "Cookie",
            "X-API-Key",
            "X-Auth-Token",
            "X-Internal-Api-Key",
            InternalServiceSignature.SignatureHeader,
            InternalServiceSignature.StatutorySignatureHeader,
            "X-Session-Token",
            "Proxy-Authorization",
            "X-Document-Token",
        ]);
        options.SensitiveHeaders.Count(h => h.Equals("Authorization", StringComparison.OrdinalIgnoreCase)).Should().Be(1);
    }

    [Fact]
    public async Task InvokeAsync_OmitsBuiltInAndConfiguredSensitiveHeadersEvenWhenConfigOverridesArray()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Logging:RequestLogging:LogRequestHeaders"] = "true",
                ["Logging:RequestLogging:SensitiveHeaders:0"] = "X-Document-Token",
            })
            .Build();

        var options = RequestLoggingMiddlewareExtensions.BindRequestLoggingOptions(configuration);
        var sink = new LogSink();
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/finance/invoices";
        context.Request.Headers["Authorization"] = "Bearer super-secret-jwt";
        context.Request.Headers["X-Internal-Api-Key"] = "internal-secret-key";
        context.Request.Headers[InternalServiceSignature.SignatureHeader] = "hmac-sig-secret";
        context.Request.Headers["X-Session-Token"] = "session-secret";
        context.Request.Headers["X-Document-Token"] = "doc-secret";
        context.Request.Headers["X-Safe-Header"] = "visible-value";

        var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, sink.Logger<RequestLoggingMiddleware>(), options);

        await middleware.InvokeAsync(context);

        var allLogs = string.Join("\n", sink.Entries.Select(e => e.Text));
        allLogs.Should().Contain("visible-value");
        allLogs.Should().NotContain("super-secret-jwt");
        allLogs.Should().NotContain("internal-secret-key");
        allLogs.Should().NotContain("hmac-sig-secret");
        allLogs.Should().NotContain("session-secret");
        allLogs.Should().NotContain("doc-secret");
    }
}
