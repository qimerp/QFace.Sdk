namespace QFace.Sdk.RabbitMq.Actors;

// Keep connection ownership in the supervisor. A failed dial must not poison
// a Lazy<T> or prevent the children from scheduling their next attempt.
internal sealed class ConsumerConnection : IDisposable
{
    private readonly object _gate = new();
    private readonly Func<IConnection> _dial;
    private IConnection? _current;
    private bool _disposed;

    internal ConsumerConnection(Func<IConnection> dial) => _dial = dial;

    internal IConnection Get()
    {
        lock (_gate)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(ConsumerConnection));
            if (_current?.IsOpen == true) return _current;
            var previous = _current;
            _current = null;
            previous?.Dispose();
            return _current = _dial();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _current?.Dispose();
            _current = null;
        }
    }
}
