namespace QimErp.Shared.Common.Sync;

public static class SyncSourceVersionGuard
{
    /// <summary><paramref name="eventVersion"/> &lt;= 0 means the publisher supplied no version.</summary>
    public static bool ShouldApplySnapshot(long currentSourceVersion, long eventVersion)
        => eventVersion <= 0 || eventVersion > currentSourceVersion;
}
