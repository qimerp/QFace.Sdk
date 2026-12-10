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
            if (!_options.Enabled)
            {
                await _next(context);
                return;
            }

            if (ShouldExcludePath(context.Request.Path))
            {
                await _next(context);
                return;
            }

            var originalBodyStream = context.Response.Body;

            using var memoryStream = new MemoryStream();
            context.Response.Body = memoryStream;

            try
            {
                await _next(context);

                await LogResponseAsync(context, memoryStream, originalBodyStream);
            }
            finally
            {
                // Restore even on exception, or upstream exception middleware writes into the disposed MemoryStream.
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

    private async Task LogResponseAsync(HttpContext context, MemoryStream memoryStream, Stream originalBodyStream)
    {
        var response = context.Response;
        var request = context.Request;

        if (ShouldExcludeStatusCode(response.StatusCode))
        {
            memoryStream.Position = 0;
            await memoryStream.CopyToAsync(originalBodyStream);
            return;
        }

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
            memoryStream.Position = 0;
            await memoryStream.CopyToAsync(originalBodyStream);
            return;
        }

        var userService = context.RequestServices.GetService<ICurrentUserService>();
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

        if (_options.LogResponseBody && (isError || ShouldLogResponseBody(response.ContentType)))
        {
            var body = await GetResponseBodyAsync(memoryStream);
            if (!string.IsNullOrEmpty(body))
            {
                if (body.Length > _options.MaxBodyLength)
                {
                    body = body[.._options.MaxBodyLength] + "... [truncated]";
                }

                _logger.Log(statusLogLevel, "Response Body ({StatusCode}): {Body}", response.StatusCode, body);
            }
        }

        memoryStream.Position = 0;
        await memoryStream.CopyToAsync(originalBodyStream);
    }

    private static bool ShouldLogResponseBody(string? contentType)
    {
        if (string.IsNullOrEmpty(contentType))
            return false;

        return contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("text/", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("application/xml", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> GetResponseBodyAsync(MemoryStream memoryStream)
    {
        try
        {
            memoryStream.Position = 0;
            using var reader = new StreamReader(memoryStream, Encoding.UTF8, leaveOpen: true);
            var body = await reader.ReadToEndAsync();

            if (!string.IsNullOrEmpty(body))
            {
                try
                {
                    var jsonDocument = JsonDocument.Parse(body);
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