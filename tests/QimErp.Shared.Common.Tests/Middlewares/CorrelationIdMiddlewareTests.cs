using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using QimErp.Shared.Common.Middlewares;
using Xunit;

namespace QimErp.Shared.Common.Tests.Middlewares;

public sealed class CorrelationIdMiddlewareTests
{
    [Theory]
    [InlineData("corr-55e1c0")]
    [InlineData("req_01.AB-9z")]
    [InlineData("a")]
    public async Task Accepts_valid_incoming_correlation_id(string incoming)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = incoming;
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        context.Items[CorrelationIdMiddleware.HttpContextItemKey].Should().Be(incoming);
    }

    [Fact]
    public async Task Accepts_64_char_correlation_id()
    {
        var maxValid = new string('a', 64);
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = maxValid;
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        context.Items[CorrelationIdMiddleware.HttpContextItemKey].Should().Be(maxValid);
    }

    [Theory]
    [InlineData("abc\r\nX-Injected: evil")]
    [InlineData("abc\nforged-log-line")]
    [InlineData("abc\rforged")]
    [InlineData("abc\n")]
    [InlineData("abc\0def")]
    [InlineData("abc\tdef")]
    [InlineData("has space")]
    [InlineData("path/traversal")]
    [InlineData("   ")]
    [InlineData("")]
    public async Task Rejects_unsafe_incoming_correlation_id_and_generates_fresh_guid(string unsafeValue)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = unsafeValue;
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        var assigned = (string)context.Items[CorrelationIdMiddleware.HttpContextItemKey]!;
        assigned.Should().NotBe(unsafeValue);
        assigned.Should().MatchRegex("^[0-9a-f]{32}$");
        Guid.Parse(assigned).Version.Should().Be(7);
    }

    [Fact]
    public async Task Rejects_oversized_correlation_id_and_generates_fresh_guid()
    {
        var oversized = new string('x', 65);
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = oversized;
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        var assigned = (string)context.Items[CorrelationIdMiddleware.HttpContextItemKey]!;
        assigned.Should().NotBe(oversized);
        assigned.Should().MatchRegex("^[0-9a-f]{32}$");
        Guid.Parse(assigned).Version.Should().Be(7);
    }

    [Fact]
    public async Task Rejects_duplicate_correlation_id_headers_and_generates_fresh_guid()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = new Microsoft.Extensions.Primitives.StringValues(["corr-1", "corr-2"]);
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        var assigned = (string)context.Items[CorrelationIdMiddleware.HttpContextItemKey]!;
        assigned.Should().NotBe("corr-1").And.NotBe("corr-2");
        assigned.Should().MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task Writes_sanitized_correlation_id_to_response_header_on_starting()
    {
        var context = new DefaultHttpContext();
        Func<Task>? onStarting = null;
        var responseFeature = new TestHttpResponseFeature(cb => onStarting = cb);
        context.Features.Set<IHttpResponseFeature>(responseFeature);
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "bad\r\nheader";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);
        onStarting.Should().NotBeNull();
        await onStarting!();

        var assigned = (string)context.Items[CorrelationIdMiddleware.HttpContextItemKey]!;
        responseFeature.Headers[CorrelationIdMiddleware.HeaderName].ToString().Should().Be(assigned);
    }

    private sealed class TestHttpResponseFeature(Action<Func<Task>> register) : IHttpResponseFeature
    {
        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = new MemoryStream();
        public bool HasStarted => false;
        public void OnStarting(Func<object, Task> callback, object state) => register(() => callback(state));
        public void OnCompleted(Func<object, Task> callback, object state) { }
    }
}
