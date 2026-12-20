namespace QimErp.Shared.Common.Events;

public abstract class DomainEvent : IDomainEvent
{
    public DateTime OccurredOn { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string? TriggeredBy { get; set; }
    public string UserEmail { get; set; } = string.Empty;
    public string? UserName { get; set; }

    public string? CorrelationId { get; set; }

    /// <summary>Source entity optimistic version at publish time. 0 = not supplied (legacy consumers apply unconditionally).</summary>
    public long Version { get; set; }

    protected DomainEvent()
    {
        OccurredOn = DateTime.UtcNow;
    }

    protected DomainEvent(string tenantId, string? userEmail, string? triggeredBy = null, string? userName = null)
    {
        OccurredOn = DateTime.UtcNow;
        TenantId = tenantId;
        TriggeredBy = triggeredBy;
        UserEmail = userEmail ?? string.Empty;
        UserName = userName;
    }
    protected DomainEvent(Guid tenantId, string? userEmail, string? triggeredBy = null, string? userName = null)
    {
        OccurredOn = DateTime.UtcNow;
        TenantId = tenantId.ToString();
        TriggeredBy = triggeredBy;
        UserEmail = userEmail ?? string.Empty;
        UserName = userName;
    }
}
