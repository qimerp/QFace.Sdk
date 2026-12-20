using QimErp.Shared.Common.Logging;

namespace QimErp.Shared.Common.Middlewares;

public sealed class UserLoggingScopeMiddleware(RequestDelegate next, ILoggerFactory loggerFactory)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger _logger = loggerFactory.CreateLogger("QimErp.RequestUserContext");

    public async Task InvokeAsync(HttpContext context, ICurrentUserService currentUserService)
    {
        var anonymousRequest = AnonymousRequests.ContextOf(context);
        if (AnonymousRequests.IsAnonymousEndpoint(context))
        {
            anonymousRequest ??= new AnonymousRequestContext();
            anonymousRequest.MarkAnonymous();
        }

        using (_logger.BeginUserContextScope(currentUserService, anonymousRequest))
        {
            await _next(context);
        }
    }
}

public static class UserLoggingScopeMiddlewareExtensions
{
    public static IApplicationBuilder UseUserLoggingScope(this IApplicationBuilder app) =>
        app.UseMiddleware<UserLoggingScopeMiddleware>();
}
