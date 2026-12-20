using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.ExceptionHandlers;
using QimErp.Shared.Common.Logging;
using QimErp.Shared.Common.Tests.Logging;
using Xunit;

namespace QimErp.Shared.Common.Tests.ExceptionHandlers;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task DbUpdateConcurrencyException_MapsTo409ConflictProblemDetails()
    {
        var sink = new LogSink();
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/hr/employees/123";
        context.Response.Body = new MemoryStream();
        var exception = new DbUpdateConcurrencyException("The database operation was expected to affect 1 row(s), but actually affected 0 row(s); internal table=employees.");

        var handled = await new GlobalExceptionHandler(sink.Logger<GlobalExceptionHandler>())
            .TryHandleAsync(context, exception, default);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);

        context.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(context.Response.Body);
        body.RootElement.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status409Conflict);
        body.RootElement.GetProperty("title").GetString().Should().Be("The record was changed by someone else");
        body.RootElement.GetProperty("detail").GetString().Should().Be("Another user or request modified this record at the same time. Reload it and try again.");
        body.RootElement.GetProperty("instance").GetString().Should().Be("/api/hr/employees/123");
        body.RootElement.GetProperty("code").GetString().Should().Be("CONCURRENCY_CONFLICT");
        body.RootElement.ToString().Should().NotContain("internal table=employees");

        sink.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Warning);
    }

    [Fact]
    public async Task DbUpdateConcurrencyException_OnAnonymousEndpoint_LogsTypeOnlyWithoutSensitiveMessage()
    {
        var sink = new LogSink();
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/hr/feed/questions/123";
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(AnonymousRequestMetadata.Instance), "UpdateQuestion"));
        var exception = new DbUpdateConcurrencyException("Conflict for user ama@tenant.test");

        var handled = await new GlobalExceptionHandler(sink.Logger<GlobalExceptionHandler>())
            .TryHandleAsync(context, exception, default);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        sink.Entries.Should().ContainSingle();
        sink.Entries[0].Text.Should().NotContain("ama@tenant.test");
        sink.Entries[0].Exception.Should().Contain(typeof(DbUpdateConcurrencyException).FullName!);
    }
}
