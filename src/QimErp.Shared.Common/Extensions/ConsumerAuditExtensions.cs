using QimErp.Shared.Common.Logging;

namespace QimErp.Shared.Common.Extensions;

public static class ConsumerAuditExtensions
{
    public static async Task WithAuditContextAsync(
        this ConsumerUserContextService contextService,
        string tenantId,
        string userEmail,
        Func<Task> action,
        string? userName = null,
        string? triggeredBy = null,
        ILogger? logger = null)
    {
        try
        {
            contextService.SetContext(tenantId, userEmail, userName, triggeredBy);
            if (logger != null)
            {
                var scopeItems = UserContextScopeProperties.From(tenantId, userEmail, userName, triggeredBy);
                if (scopeItems.Count > 0)
                {
                    using (logger.BeginScope(scopeItems))
                        await action();
                    return;
                }
            }

            await action();
        }
        finally
        {
            contextService.ClearContext();
        }
    }

    public static Task WithAuditContextAsync(
        this ConsumerUserContextService contextService,
        DomainEvent @event,
        Func<Task> action,
        ILogger? logger = null)
    {
        return contextService.WithAuditContextAsync(
            @event.TenantId,
            @event.UserEmail,
            action,
            @event.UserName,
            @event.TriggeredBy,
            logger);
    }

    public static async Task<T> WithAuditContextAsync<T>(
        this ConsumerUserContextService contextService,
        string tenantId,
        string userEmail,
        Func<Task<T>> func,
        string? userName = null,
        string? triggeredBy = null,
        ILogger? logger = null)
    {
        try
        {
            contextService.SetContext(tenantId, userEmail, userName, triggeredBy);
            if (logger != null)
            {
                var scopeItems = UserContextScopeProperties.From(tenantId, userEmail, userName, triggeredBy);
                if (scopeItems.Count > 0)
                {
                    using (logger.BeginScope(scopeItems))
                        return await func();
                }
            }

            return await func();
        }
        finally
        {
            contextService.ClearContext();
        }
    }

}
