namespace QimErp.Shared.Common.Events;

public interface IDomainEventHandler<in TDomainEvent> : INotificationHandler<TDomainEvent>
    where TDomainEvent : IDomainEvent
{
}

public abstract class DomainEventHandler<TDomainEvent> : IDomainEventHandler<TDomainEvent>
    where TDomainEvent : IDomainEvent
{
    protected readonly ILogger Logger;

    protected DomainEventHandler(ILogger logger)
    {
        Logger = logger;
    }

    public async Task Handle(TDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        try
        {
            Logger.LogDebug("Handling domain event {EventType} at {OccurredOn}", 
                typeof(TDomainEvent).Name, domainEvent.OccurredOn);

            await HandleDomainEvent(domainEvent, cancellationToken);

            Logger.LogDebug("Successfully handled domain event {EventType} at {OccurredOn}", 
                typeof(TDomainEvent).Name, domainEvent.OccurredOn);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error handling domain event {EventType} at {OccurredOn}", 
                typeof(TDomainEvent).Name, domainEvent.OccurredOn);
            throw;
        }
    }

    protected abstract Task HandleDomainEvent(TDomainEvent domainEvent, CancellationToken cancellationToken);
}
