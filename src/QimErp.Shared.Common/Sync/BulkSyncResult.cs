namespace QimErp.Shared.Common.Sync;

public sealed class BulkSyncResult
{
    public int Processed { get; set; }
    public List<BulkSyncItemFailure> Failed { get; set; } = [];
    public List<BulkSyncItemFailure> Skipped { get; set; } = [];

    public void Merge(BulkSyncResult other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Processed += other.Processed;
        Failed.AddRange(other.Failed);
        Skipped.AddRange(other.Skipped);
    }
}

/// <summary><see cref="Reason"/> is always a <see cref="BulkSyncReasons"/> code, never exception text.</summary>
public sealed record BulkSyncItemFailure(Guid Id, string Reason, bool Retryable);

public sealed class BulkSyncItemException(string reason, bool retryable) : Exception(reason)
{
    public string Reason { get; } = reason;
    public bool Retryable { get; } = retryable;
}

public abstract record BulkSyncItemOutcome
{
    public static readonly BulkSyncItemOutcome Processed = new ProcessedOutcome();

    public static BulkSyncItemOutcome Skip(string reason) => new SkippedOutcome(reason);

    private protected BulkSyncItemOutcome()
    {
    }

    internal sealed record ProcessedOutcome : BulkSyncItemOutcome;

    internal sealed record SkippedOutcome(string Reason) : BulkSyncItemOutcome;
}
