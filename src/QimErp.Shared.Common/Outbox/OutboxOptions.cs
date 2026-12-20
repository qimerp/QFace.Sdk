namespace QimErp.Shared.Common.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    /// <summary>When false, <see cref="IOutbox"/> still writes rows but the relay does not start.</summary>
    public bool RelayEnabled { get; set; } = true;

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(1);

    public TimeSpan ClaimLease { get; set; } = TimeSpan.FromSeconds(30);

    public int BatchSize { get; set; } = 100;

    public int DispatchWorkerCount { get; set; } = 8;

    public int MaxAttempts { get; set; } = 10;

    /// <summary>Zero (default) disables the purge; leave it off for services that read processed rows as history (CoreHr).</summary>
    public TimeSpan ProcessedRetention { get; set; } = TimeSpan.Zero;

    public TimeSpan PurgeInterval { get; set; } = TimeSpan.FromHours(1);

    public int PurgeBatchSize { get; set; } = 1000;

    public int PurgeMaxBatchesPerRun { get; set; } = 20;

    /// <summary>EventType to transports; absent types use <see cref="DefaultTransports"/>.</summary>
    public Dictionary<string, string[]> Routing { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public string[] DefaultTransports { get; set; } = [OutboxTransports.InProcess];

    public Dictionary<string, OutboxTemporalRoute> Temporal { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);
}

public sealed class OutboxTemporalRoute
{
    public string WorkflowType { get; set; } = string.Empty;

    /// <summary>Base task queue (SDK appends <c>Temporal:TaskQueueSuffix</c> when present).</summary>
    public string TaskQueue { get; set; } = string.Empty;
}
