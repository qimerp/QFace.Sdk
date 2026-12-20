using QimErp.Shared.Common.Logging;

namespace QimErp.Shared.Common.Middlewares;

public class ResponseLoggingOptions
{
    public bool Enabled { get; set; } = true;
    public bool LogResponseBody { get; set; } = false;
    public bool LogResponseHeaders { get; set; } = true;
    public int MaxBodyLength { get; set; } = 4096;
    public string[] ExcludedPaths { get; set; } = { "/health", "/metrics", "/favicon.ico" };
    public int[] ExcludedStatusCodes { get; set; } = { 404, 405 };
    public LogLevel LogLevel { get; set; } = LogLevel.Information;
}

public class ResponseLoggingMiddleware
{
    // Stays below the 85 KB LOH threshold so large responses/exports never spike memory.
    public const int MaxCapturedBodyBytes = 64 * 1024;

    private readonly RequestDelegate _next;
    private readonly ILogger<ResponseLoggingMiddleware> _logger;
    private readonly ResponseLoggingOptions _options;

    public ResponseLoggingMiddleware(RequestDelegate next, ILogger<ResponseLoggingMiddleware> logger, ResponseLoggingOptions? options = null)
    {
        _next = next;
        _logger = logger;
        _options = options ?? new ResponseLoggingOptions();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            if (!_options.Enabled || ShouldExcludePath(context.Request.Path))
            {
                await _next(context);
                return;
            }

            if (!_options.LogResponseBody)
            {
                await _next(context);
                LogResponse(context, capturedBytes: null, captureTruncated: false);
                return;
            }

            var originalBodyStream = context.Response.Body;
            using var captureStream = new BoundedResponseCaptureStream(originalBodyStream, MaxCapturedBodyBytes);
            context.Response.Body = captureStream;

            try
            {
                await _next(context);
                LogResponse(context, captureStream.GetCapturedBytes(), captureStream.Truncated);
            }
            finally
            {
                context.Response.Body = originalBodyStream;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(AnonymousRequests.IsAnonymous(context) ? AnonymousRequests.TypeOnly(ex) : ex,
                "Error processing response for {Method} {Path}", context.Request.Method, context.Request.Path);
            throw;
        }
    }

    private bool ShouldExcludePath(PathString path)
    {
        return _options.ExcludedPaths.Any(excludedPath =>
            path.StartsWithSegments(excludedPath, StringComparison.OrdinalIgnoreCase));
    }

    private bool ShouldExcludeStatusCode(int statusCode)
    {
        return _options.ExcludedStatusCodes.Contains(statusCode);
    }

    private void LogResponse(HttpContext context, byte[]? capturedBytes, bool captureTruncated)
    {
        var response = context.Response;
        var request = context.Request;

        if (ShouldExcludeStatusCode(response.StatusCode))
            return;

        var isError = response.StatusCode >= 400;
        var statusLogLevel = response.StatusCode switch
        {
            >= 500 => LogLevel.Error,
            >= 400 => LogLevel.Warning,
            _ => _options.LogLevel,
        };

        if (AnonymousRequests.IsAnonymous(context))
        {
            _logger.Log(statusLogLevel, "HTTP response {StatusCode} {Method} {Path}",
                response.StatusCode, request.Method, request.Path.Value ?? "");
            return;
        }

        var userService = context.RequestServices?.GetService<ICurrentUserService>();
        using (_logger.BeginUserContextScope(userService))
        {
            _logger.Log(
                statusLogLevel,
                "HTTP response {StatusCode} {Method} {Path} {RequestId}",
                response.StatusCode,
                request.Method,
                request.Path.Value ?? "",
                context.TraceIdentifier);
        }

        if (_options.LogResponseHeaders)
        {
            var headers = response.Headers
                .Where(h => !h.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(h => h.Key, h => h.Value.ToString());
            if (headers.Any())
            {
                _logger.LogDebug("Response Headers: {@Headers}", headers);
            }
        }

        if (_options.LogResponseBody && capturedBytes is { Length: > 0 } && (isError || ShouldLogResponseBody(response.ContentType)))
        {
            var body = FormatResponseBody(capturedBytes, captureTruncated);
            if (!string.IsNullOrEmpty(body))
            {
                if (body.Length > _options.MaxBodyLength)
                {
                    body = body[.._options.MaxBodyLength] + "... [truncated]";
                }
                else if (captureTruncated)
                {
                    body += "... [truncated]";
                }

                _logger.Log(statusLogLevel, "Response Body ({StatusCode}): {Body}", response.StatusCode, body);
            }
        }
    }

    private static bool ShouldLogResponseBody(string? contentType)
    {
        if (string.IsNullOrEmpty(contentType))
            return false;

        return contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("text/", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("application/xml", StringComparison.OrdinalIgnoreCase);
    }

    private string FormatResponseBody(byte[] capturedBytes, bool captureTruncated)
    {
        try
        {
            var body = Encoding.UTF8.GetString(capturedBytes);
            if (!captureTruncated && !string.IsNullOrEmpty(body))
            {
                try
                {
                    using var jsonDocument = JsonDocument.Parse(body);
                    return JsonSerializer.Serialize(jsonDocument, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
                }
                catch
                {
                    return body;
                }
            }

            return body;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read response body");
            return string.Empty;
        }
    }

    /// <summary>Pass-through wrapper that forwards all writes immediately while capping captured bytes.</summary>
    internal sealed class BoundedResponseCaptureStream(Stream inner, int maxCaptureBytes) : Stream
    {
        private readonly MemoryStream _captured = new(Math.Min(maxCaptureBytes, 4096));
        private int _capturedLength;

        public bool Truncated { get; private set; }
        public int CapturedLength => _capturedLength;

        public byte[] GetCapturedBytes() => _captured.ToArray();

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() => inner.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public override void Write(byte[] buffer, int offset, int count)
        {
            Capture(buffer.AsSpan(offset, count));
            inner.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Capture(buffer);
            inner.Write(buffer);
        }

        public override void WriteByte(byte value)
        {
            Capture([value]);
            inner.WriteByte(value);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            Capture(buffer.AsSpan(offset, count));
            return inner.WriteAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Capture(buffer.Span);
            return inner.WriteAsync(buffer, cancellationToken);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => inner.SetLength(value);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _captured.Dispose();
            base.Dispose(disposing);
        }

        private void Capture(ReadOnlySpan<byte> data)
        {
            if (data.IsEmpty)
                return;

            var remaining = maxCaptureBytes - _capturedLength;
            if (remaining <= 0)
            {
                Truncated = true;
                return;
            }

            if (data.Length > remaining)
            {
                _captured.Write(data[..remaining]);
                _capturedLength += remaining;
                Truncated = true;
            }
            else
            {
                _captured.Write(data);
                _capturedLength += data.Length;
            }
        }
    }
}

public static class ResponseLoggingMiddlewareExtensions
{
    public static IApplicationBuilder UseResponseLogging(this IApplicationBuilder builder, Action<ResponseLoggingOptions>? configureOptions = null)
    {
        var options = new ResponseLoggingOptions();
        configureOptions?.Invoke(options);

        return builder.UseMiddleware<ResponseLoggingMiddleware>(options);
    }

    public static IApplicationBuilder UseResponseLogging(this IApplicationBuilder builder, IConfiguration configuration)
    {
        var options = new ResponseLoggingOptions();
        configuration.GetSection("Logging:ResponseLogging").Bind(options);

        return builder.UseMiddleware<ResponseLoggingMiddleware>(options);
    }

    public static IApplicationBuilder UseResponseLogging(this IApplicationBuilder builder, IConfiguration configuration, Action<ResponseLoggingOptions>? configureOptions = null)
    {
        var options = new ResponseLoggingOptions();
        configuration.GetSection("Logging:ResponseLogging").Bind(options);
        configureOptions?.Invoke(options);

        return builder.UseMiddleware<ResponseLoggingMiddleware>(options);
    }
}