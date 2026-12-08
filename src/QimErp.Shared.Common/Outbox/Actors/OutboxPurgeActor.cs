using Akka.Actor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace QimErp.Shared.Common.Outbox.Actors;

/// <summary>
/// Periodically deletes processed outbox rows past <see cref="OutboxOptions.ProcessedRetention"/>.
/// </summary>
internal sealed class OutboxPurgeActor : ReceiveActor, IWithTimers
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(1);

    public ITimerScheduler Timers { get; set; } = null!;

    private readonly IServiceScopeFactory _scopes;
    private readonly OutboxOptions _options;
    private readonly ILogger _logger;

    public OutboxPurgeActor(
        IServiceScopeFactory scopes,
        IOptions<OutboxOptions> options,
        ILoggerFactory loggerFactory)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = loggerFactory.CreateLogger<OutboxPurgeActor>();

        ReceiveAsync<OutboxPurgeTick>(OnTickAsync);
    }

    protected override void PreStart()
    {
        var interval = _options.PurgeInterval <= TimeSpan.Zero
            ? TimeSpan.FromHours(1)
            : _options.PurgeInterval;
        Timers.StartPeriodicTimer("outbox-purge", OutboxPurgeTick.Instance, InitialDelay, interval);
    }

    private async Task OnTickAsync(OutboxPurgeTick _)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<OutboxStore>();
            var deleted = await store.PurgeProcessedAsync(
                _options.ProcessedRetention,
                _options.PurgeBatchSize,
                _options.PurgeMaxBatchesPerRun,
                CancellationToken.None);

            OutboxMetrics.RecordPurged(deleted);

            if (deleted > 0)
            {
                _logger.LogInformation(
                    "Outbox purge deleted {Count} processed row(s) older than {Retention}",
                    deleted, _options.ProcessedRetention);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Outbox purge tick failed");
        }
    }
}
