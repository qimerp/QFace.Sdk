namespace QimErp.Shared.Common.Outbox;

public interface IEventTransport
{
    string Name { get; }

    Task SendAsync(EventEnvelope envelope, CancellationToken cancellationToken = default);
}
