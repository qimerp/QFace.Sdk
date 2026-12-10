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
            !string.IsNullOrWhiteSpace(incoming.FirstOrDefault()))
        {
            correlationId = incoming.First()!.Trim();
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
}

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}
