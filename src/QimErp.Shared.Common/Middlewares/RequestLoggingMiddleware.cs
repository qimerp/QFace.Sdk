using QimErp.Shared.Common.Filters;
using QimErp.Shared.Common.Logging;

namespace QimErp.Shared.Common.Middlewares;

public class RequestLoggingOptions
{
    public static readonly string[] DefaultSensitiveHeaders =
    {
        "Authorization",
        "Cookie",
        "X-API-Key",
        "X-Auth-Token",
        "X-Internal-Api-Key",
        InternalServiceSignature.SignatureHeader,
        InternalServiceSignature.StatutorySignatureHeader,
        "X-Session-Token",
        "Proxy-Authorization"
    };

    public bool Enabled { get; set; } = true;
    public bool LogRequestBody { get; set; } = false;
    public bool LogRequestHeaders { get; set; } = true;
    public bool LogQueryString { get; set; } = false;
    public int MaxBodyLength { get; set; } = 4096;
    public string[] ExcludedPaths { get; set; } = { "/health", "/metrics", "/favicon.ico" };
    public string[] SensitiveHeaders { get; set; } = [.. DefaultSensitiveHeaders];
    public string[] QueryValueAllowList { get; set; } = { "page", "pageNumber", "pageSize", "sortBy", "sortOrder", "orderBy", "sortDirection" };
    public LogLevel LogLevel { get; set; } = LogLevel.Information;
}

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;
    private readonly RequestLoggingOptions _options;
    private readonly HashSet<string> _sensitiveHeaders;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger, RequestLoggingOptions? options = null)
    {
        _next = next;
        _logger = logger;
        _options = options ?? new RequestLoggingOptions();
        _sensitiveHeaders = MergeSensitiveHeaders(_options.SensitiveHeaders);
    }

    internal static HashSet<string> MergeSensitiveHeaders(IEnumerable<string>? configured)
    {
        var merged = new HashSet<string>(RequestLoggingOptions.DefaultSensitiveHeaders, StringComparer.OrdinalIgnoreCase);
        if (configured is null)
            return merged;

        foreach (var header in configured)
        {
            if (!string.IsNullOrWhiteSpace(header))
                merged.Add(header.Trim());
        }

        return merged;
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

            await LogRequestAsync(context);
            
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(AnonymousRequests.IsAnonymous(context) ? AnonymousRequests.TypeOnly(ex) : ex,
                "Error processing request {Method} {Path}", context.Request.Method, context.Request.Path);
            throw;
        }
    }

    private bool ShouldExcludePath(PathString path)
    {
        return _options.ExcludedPaths.Any(excludedPath => 
            path.StartsWithSegments(excludedPath, StringComparison.OrdinalIgnoreCase));
    }

    private async Task LogRequestAsync(HttpContext context)
    {
        var request = context.Request;
        if (AnonymousRequests.IsAnonymousEndpoint(context))
        {
            _logger.Log(_options.LogLevel, "HTTP request {Method} {Path}", request.Method, request.Path.Value ?? "");
            return;
        }

        var pathAndQuery = request.Path.Value ?? "";
        if (_options.LogQueryString && request.Query.Count > 0)
            pathAndQuery += "?" + string.Join("&", request.Query.Select(q =>
                _options.QueryValueAllowList.Contains(q.Key, StringComparer.OrdinalIgnoreCase)
                    ? $"{q.Key}={q.Value}"
                    : $"{q.Key}=***"));

        _logger.Log(
            _options.LogLevel,
            "HTTP request {Method} {PathAndQuery} {RemoteIpAddress} {RequestId} {ConnectionId}",
            request.Method,
            pathAndQuery,
            context.Connection.RemoteIpAddress?.ToString(),
            context.TraceIdentifier,
            context.Connection.Id);

        if (_options.LogRequestHeaders)
        {
            var headers = request.Headers
                .Where(h => !IsSensitiveHeader(h.Key))
                .ToDictionary(h => h.Key, h => h.Value.ToString());
            
            if (headers.Any())
            {
                _logger.LogDebug("Request Headers: {@Headers}", headers);
            }
        }

        if (_options.LogRequestBody && ShouldLogRequestBody(request.Method))
        {
            var body = await GetRequestBodyAsync(request);
            if (!string.IsNullOrEmpty(body))
            {
                if (body.Length > _options.MaxBodyLength)
                {
                    body = body[.._options.MaxBodyLength] + "... [truncated]";
                }
                
                _logger.Log(_options.LogLevel, "Request Body: {Body}", body);
            }
        }
    }

    private static bool ShouldLogRequestBody(string method)
    {
        return method.Equals("POST", StringComparison.OrdinalIgnoreCase) ||
               method.Equals("PUT", StringComparison.OrdinalIgnoreCase) ||
               method.Equals("PATCH", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsSensitiveHeader(string headerName) => _sensitiveHeaders.Contains(headerName);

    private async Task<string> GetRequestBodyAsync(HttpRequest request)
    {
        try
        {
            request.EnableBuffering();

            using var reader = new StreamReader(
                request.Body,
                encoding: Encoding.UTF8,
                detectEncodingFromByteOrderMarks: false,
                leaveOpen: true);

            var body = await reader.ReadToEndAsync();
            
            request.Body.Position = 0;

            if (IsJsonContent(request.ContentType) && !string.IsNullOrEmpty(body))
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
            _logger.LogWarning(ex, "Failed to read request body");
            return string.Empty;
        }
    }

    private static bool IsJsonContent(string? contentType)
    {
        return !string.IsNullOrEmpty(contentType) && 
               contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase);
    }
}

public static class RequestLoggingMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder builder, Action<RequestLoggingOptions>? configureOptions = null)
    {
        var options = new RequestLoggingOptions();
        configureOptions?.Invoke(options);
        options.SensitiveHeaders = [.. RequestLoggingMiddleware.MergeSensitiveHeaders(options.SensitiveHeaders)];

        return builder.UseMiddleware<RequestLoggingMiddleware>(options);
    }

    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder builder, IConfiguration configuration)
    {
        var options = BindRequestLoggingOptions(configuration);
        return builder.UseMiddleware<RequestLoggingMiddleware>(options);
    }

    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder builder, IConfiguration configuration, Action<RequestLoggingOptions>? configureOptions = null)
    {
        var options = BindRequestLoggingOptions(configuration);
        configureOptions?.Invoke(options);
        options.SensitiveHeaders = [.. RequestLoggingMiddleware.MergeSensitiveHeaders(options.SensitiveHeaders)];
        return builder.UseMiddleware<RequestLoggingMiddleware>(options);
    }

    internal static RequestLoggingOptions BindRequestLoggingOptions(IConfiguration configuration)
    {
        var options = new RequestLoggingOptions();
        configuration.GetSection("Logging:RequestLogging").Bind(options);
        // ConfigurationBinder replaces array properties instead of merging; union with defaults so built-in secret headers cannot be dropped.
        options.SensitiveHeaders = [.. RequestLoggingMiddleware.MergeSensitiveHeaders(options.SensitiveHeaders)];
        return options;
    }
}
