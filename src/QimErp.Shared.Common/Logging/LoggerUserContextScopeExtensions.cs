namespace QimErp.Shared.Common.Logging;

public static class LoggerUserContextScopeExtensions
{
    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();
        public void Dispose() { }
    }

    public static IDisposable BeginUserContextScope(this ILogger logger, ICurrentUserService? user) =>
        logger.BeginUserContextScope(user, null);

    public static IDisposable BeginUserContextScope(
        this ILogger logger,
        ICurrentUserService? user,
        AnonymousRequestContext? anonymousRequest)
    {
        if (user == null)
            return NullScope.Instance;
        var state = new UserContextScopeState(user.GetTenantId(), user.GetUserId(), anonymousRequest);
        return state.Count == 0 ? NullScope.Instance : logger.BeginScope(state)!;
    }

    public static IDisposable BeginUserContextScope(
        this ILogger logger,
        string? tenantId,
        string? userEmail,
        string? userName,
        string? userId = null)
    {
        var items = UserContextScopeProperties.From(tenantId, userEmail, userName, userId);
        return items.Count == 0 ? NullScope.Instance : logger.BeginScope(items)!;
    }

    public static IDisposable BeginMediatrObservabilityScope(
        this ILogger logger,
        ICurrentUserService currentUser,
        string requestTypeName)
    {
        var items = new List<KeyValuePair<string, object>>(5);
        var correlationId = currentUser.GetCorrelationId();
        if (!string.IsNullOrWhiteSpace(correlationId))
            items.Add(new KeyValuePair<string, object>("CorrelationId", correlationId));

        AddTenant(items, currentUser);

        var actorId = currentUser.GetUserId();
        items.Add(new KeyValuePair<string, object>("UserId", string.IsNullOrWhiteSpace(actorId) ? "unknown" : actorId));

        items.Add(new KeyValuePair<string, object>("RequestType", requestTypeName));

        return items.Count == 0 ? NullScope.Instance : logger.BeginScope(items)!;
    }

    public static IDisposable BeginAnonymousMediatrScope(
        this ILogger logger,
        ICurrentUserService currentUser,
        string requestTypeName)
    {
        var items = new List<KeyValuePair<string, object>>(2);
        AddTenant(items, currentUser);
        items.Add(new KeyValuePair<string, object>("RequestType", requestTypeName));
        return logger.BeginScope(items)!;
    }

    private static void AddTenant(List<KeyValuePair<string, object>> items, ICurrentUserService currentUser)
    {
        var tenantKey = currentUser.GetDomainName() ?? currentUser.GetTenantId();
        if (!string.IsNullOrWhiteSpace(tenantKey))
            items.Add(new KeyValuePair<string, object>("TenantId", tenantKey));
    }
}
