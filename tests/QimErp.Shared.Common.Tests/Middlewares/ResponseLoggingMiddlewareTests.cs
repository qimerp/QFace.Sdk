using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using QimErp.Shared.Common.Middlewares;
using QimErp.Shared.Common.Tests.Logging;
using Xunit;

namespace QimErp.Shared.Common.Tests.Middlewares;

public sealed class ResponseLoggingMiddlewareTests
{
    [Fact(DisplayName = "When LogResponseBody is false, Response.Body is not swapped or buffered")]
    public async Task Does_not_swap_response_body_when_body_logging_disabled()
    {
        var sink = new LogSink();
        var originalStream = new MemoryStream();
        var context = NewContext(originalStream);
        Stream? observedStream = null;

        var middleware = new ResponseLoggingMiddleware(
            async http =>
            {
                observedStream = http.Response.Body;
                await http.Response.WriteAsync("hello direct stream");
            },
            sink.Logger<ResponseLoggingMiddleware>(),
            new ResponseLoggingOptions { Enabled = true, LogResponseBody = false });

        await middleware.InvokeAsync(context);

        observedStream.Should().BeSameAs(originalStream, "no MemoryStream wrapper should be allocated when LogResponseBody is false");
        context.Response.Body.Should().BeSameAs(originalStream);
        Encoding.UTF8.GetString(originalStream.ToArray()).Should().Be("hello direct stream");
        sink.Entries.Should().Contain(e => e.Message.Contains("HTTP response 200 GET /api/items"));
        sink.Entries.Should().NotContain(e => e.Message.Contains("Response Body"));
    }

    [Fact(DisplayName = "When LogResponseBody is true, large responses stream intact while captured bytes stay capped at 64 KB")]
    public async Task Large_response_streams_intact_with_bounded_capture()
    {
        var sink = new LogSink();
        var originalStream = new MemoryStream();
        var context = NewContext(originalStream);
        var payload = new string('A', 200 * 1024);
        ResponseLoggingMiddleware.BoundedResponseCaptureStream? observedWrapper = null;

        var middleware = new ResponseLoggingMiddleware(
            async http =>
            {
                observedWrapper = http.Response.Body as ResponseLoggingMiddleware.BoundedResponseCaptureStream;
                http.Response.ContentType = "text/plain";
                await http.Response.WriteAsync(payload);
            },
            sink.Logger<ResponseLoggingMiddleware>(),
            new ResponseLoggingOptions { Enabled = true, LogResponseBody = true, MaxBodyLength = 4096 });

        await middleware.InvokeAsync(context);

        observedWrapper.Should().NotBeNull();
        observedWrapper!.Truncated.Should().BeTrue();
        observedWrapper.CapturedLength.Should().Be(ResponseLoggingMiddleware.MaxCapturedBodyBytes);
        context.Response.Body.Should().BeSameAs(originalStream);
        originalStream.Length.Should().Be(payload.Length, "all bytes must pass straight through to the client");
        sink.Entries.Should().Contain(e => e.Message.Contains("Response Body (200)") && e.Message.Contains("... [truncated]"));
    }

    [Fact(DisplayName = "Response.Body is restored to original stream when downstream throws")]
    public async Task Restores_original_stream_on_exception()
    {
        var sink = new LogSink();
        var originalStream = new MemoryStream();
        var context = NewContext(originalStream);

        var middleware = new ResponseLoggingMiddleware(
            _ => throw new InvalidOperationException("downstream failure"),
            sink.Logger<ResponseLoggingMiddleware>(),
            new ResponseLoggingOptions { Enabled = true, LogResponseBody = true });

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));

        context.Response.Body.Should().BeSameAs(originalStream);
    }

    private static DefaultHttpContext NewContext(Stream responseBody)
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "GET";
        context.Request.Path = "/api/items";
        context.Response.Body = responseBody;
        return context;
    }
}
