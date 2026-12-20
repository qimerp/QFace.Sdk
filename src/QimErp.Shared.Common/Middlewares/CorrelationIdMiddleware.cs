using QimErp.Shared.Common.Logging;

namespace QimErp.Shared.Common.Middlewares;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HttpContextItemKey = "QimErp.CorrelationId";
    public const string HeaderName = "X-Correlation-Id";

    public Task InvokeAsync(HttpContext context)
    {
        string correlationId;
        if (context.Request.Headers.TryGetValue(HeaderName, out var incoming) &&
            incoming.Count == 1 &&
            incoming[0] is { } raw &&
            IsValidCorrelationId(raw))
        {
            correlationId = raw;
        }
        else
        {
            correlationId = (AnonymousRequests.IsAnonymousEndpoint(context) ? Guid.NewGuid() : Guid.CreateVersion7()).ToString("N");
        }

        context.Items[HttpContextItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        return next(context);
    }

    private static bool IsValidCorrelationId(string value)
    {
        if (value.Length is < 1 or > 64)
            return false;

        foreach (var c in value)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-'))
                return false;
        }

        return true;
    }
}

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}
