namespace QimErp.Shared.Common.Outbox;

public interface IOutbox
{
    /// <summary>Call before <c>SaveChanges</c>; never Tell or start Temporal after save.</summary>
    void Add(IDomainEvent domainEvent, Guid entityId, long entityVersion = 0);

    void Add(string eventType, string tenantId, Guid entityId, long entityVersion, object payload);
}

public interface ITransportRouting
{
    IReadOnlyList<string> TransportsFor(string eventType);
}
