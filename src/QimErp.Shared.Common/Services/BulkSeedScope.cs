namespace QimErp.Shared.Common.Services;

/// <summary>Seeding only: makes the audit interceptor skip workflow initiation, status-change capture and domain-event publishing.</summary>
public static class BulkSeedScope
{
    private static readonly AsyncLocal<bool> Suppressed = new();

    public static bool IsSuppressed => Suppressed.Value;

    public static IDisposable Enter()
    {
        var previous = Suppressed.Value;
        Suppressed.Value = true;
        return new Restorer(previous);
    }

    private sealed class Restorer(bool previous) : IDisposable
    {
        public void Dispose() => Suppressed.Value = previous;
    }
}
