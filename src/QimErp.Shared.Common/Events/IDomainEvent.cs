namespace QimErp.Shared.Common.Events;

public interface IDomainEvent : INotification
{
    DateTime OccurredOn { get; }
    
    string TenantId { get; }
    
    string? TriggeredBy { get; }
}
public abstract record BaseDomainEvent : IDomainEvent
{
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
    public string TenantId { get; init; } = string.Empty;
    public string? TriggeredBy { get; init; }

    protected BaseDomainEvent() { }
    protected BaseDomainEvent(string tenantId, string? triggeredBy)
        => (TenantId, TriggeredBy) = (tenantId ?? string.Empty, triggeredBy);
}