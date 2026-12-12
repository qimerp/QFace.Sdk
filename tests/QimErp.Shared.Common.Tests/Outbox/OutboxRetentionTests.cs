using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Outbox;
using QimErp.Shared.Common.Services.MultiTenancy;
using Xunit;

namespace QimErp.Shared.Common.Tests.Outbox;

public sealed class OutboxRetentionTests
{
    private static readonly InMemoryDatabaseRoot SharedRoot = new();
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    [Fact]
    public async Task Purge_deletes_only_processed_rows_older_than_the_retention()
    {
        await using var provider = BuildProvider(suffix: null);
        var old = await SeedAsync(provider, processedAgo: TimeSpan.FromDays(8));
        var recent = await SeedAsync(provider, processedAgo: TimeSpan.FromDays(6));
        var pending = await SeedAsync(provider, processedAgo: null);
        var dead = await SeedAsync(provider, processedAgo: null, deadAgo: TimeSpan.FromDays(30));

        var deleted = await PurgeAsync(provider, batchSize: 100, maxBatches: 5);

        deleted.Should().Be(1);
        (await RemainingAsync(provider)).Should().BeEquivalentTo([recent, pending, dead]);
        (await RemainingAsync(provider)).Should().NotContain(old);
    }

    [Fact]
    public async Task Purge_is_bounded_by_batch_size_times_max_batches()
    {
        await using var provider = BuildProvider(suffix: null);
        for (var i = 0; i < 7; i++)
            await SeedAsync(provider, processedAgo: TimeSpan.FromDays(10));

        (await PurgeAsync(provider, batchSize: 2, maxBatches: 2)).Should().Be(4);
        (await RemainingAsync(provider)).Should().HaveCount(3);

        (await PurgeAsync(provider, batchSize: 2, maxBatches: 10)).Should().Be(3);
        (await RemainingAsync(provider)).Should().BeEmpty();
    }

    [Fact]
    public async Task Suffixed_relay_purges_only_its_own_origin()
    {
        var database = Guid.NewGuid().ToString();
        await using var local = BuildProvider("-local", database);
        var own = await SeedAsync(local, processedAgo: TimeSpan.FromDays(10), origin: "-local");
        var deployed = await SeedAsync(local, processedAgo: TimeSpan.FromDays(10), origin: "");
        var legacy = await SeedAsync(local, processedAgo: TimeSpan.FromDays(10), origin: null);

        (await PurgeAsync(local, batchSize: 100, maxBatches: 1)).Should().Be(1);

        var remaining = await RemainingAsync(local);
        remaining.Should().BeEquivalentTo([deployed, legacy]);
        remaining.Should().NotContain(own);
    }

    [Theory]
    [InlineData(0, 100, 1)]
    [InlineData(7, 0, 1)]
    [InlineData(7, 100, 0)]
    public async Task Purge_with_a_non_positive_setting_deletes_nothing(int retentionDays, int batchSize, int maxBatches)
    {
        await using var provider = BuildProvider(suffix: null);
        await SeedAsync(provider, processedAgo: TimeSpan.FromDays(30));

        await using var scope = provider.CreateAsyncScope();
        var deleted = await scope.ServiceProvider.GetRequiredService<OutboxStore>()
            .PurgeProcessedAsync(TimeSpan.FromDays(retentionDays), batchSize, maxBatches, CancellationToken.None);

        deleted.Should().Be(0);
        (await RemainingAsync(provider)).Should().HaveCount(1);
    }

    [Fact]
    public async Task Purge_is_disabled_by_default()
    {
        await using var provider = BuildProvider(suffix: null);
        await SeedAsync(provider, processedAgo: TimeSpan.FromDays(365));
        var options = new OutboxOptions();

        await using var scope = provider.CreateAsyncScope();
        var deleted = await scope.ServiceProvider.GetRequiredService<OutboxStore>().PurgeProcessedAsync(
            options.ProcessedRetention, options.PurgeBatchSize, options.PurgeMaxBatchesPerRun, CancellationToken.None);

        options.ProcessedRetention.Should().Be(TimeSpan.Zero);
        deleted.Should().Be(0);
        (await RemainingAsync(provider)).Should().HaveCount(1);
    }

    [Fact]
    public async Task Enabled_purge_with_default_batching_deletes_old_processed_rows()
    {
        await using var provider = BuildProvider(suffix: null);
        await SeedAsync(provider, processedAgo: TimeSpan.FromDays(8));
        var options = new OutboxOptions { ProcessedRetention = Retention };

        await using var scope = provider.CreateAsyncScope();
        var deleted = await scope.ServiceProvider.GetRequiredService<OutboxStore>().PurgeProcessedAsync(
            options.ProcessedRetention, options.PurgeBatchSize, options.PurgeMaxBatchesPerRun, CancellationToken.None);

        deleted.Should().Be(1);
        (await RemainingAsync(provider)).Should().BeEmpty();
    }

    [Fact]
    public async Task Purge_never_deletes_dead_rows_even_when_processed_is_set()
    {
        await using var provider = BuildProvider(suffix: null);
        var deadAndProcessed = await SeedAsync(
            provider, processedAgo: TimeSpan.FromDays(30), deadAgo: TimeSpan.FromDays(30));

        (await PurgeAsync(provider, batchSize: 100, maxBatches: 5)).Should().Be(0);
        (await RemainingAsync(provider)).Should().Equal(deadAndProcessed);
    }

    [Fact]
    public void Postgres_purge_is_parameterised_batched_and_skips_locked_rows()
    {
        var sql = RenderPurgeSql(new OutboxOrigin("-local"), out var parameters);

        sql.Should().StartWith("DELETE FROM \"OutboxMessages\"");
        sql.Should().Contain("\"ProcessedAt\" IS NOT NULL").And.Contain("AND \"DeadAt\" IS NULL");
        sql.Should().Contain("\"ProcessedAt\" < now() - (@p0 * interval '1 second')");
        sql.Should().Contain("AND \"Origin\" = @p2").And.NotContain("IS NULL)");
        sql.Should().Contain("LIMIT @p1").And.Contain("FOR UPDATE SKIP LOCKED");
        parameters["p0"].Should().Be(Retention.TotalSeconds);
        parameters["p1"].Should().Be(500);
        parameters["p2"].Should().Be("-local");
    }

    [Fact]
    public void Postgres_purge_for_the_deployed_relay_includes_null_origin_rows()
    {
        var sql = RenderPurgeSql(OutboxOrigin.Deployed, out var parameters);

        sql.Should().Contain("AND (\"Origin\" = @p2 OR \"Origin\" IS NULL)");
        parameters["p2"].Should().Be(string.Empty);
    }

    private static string RenderPurgeSql(OutboxOrigin origin, out Dictionary<string, object?> parameters)
    {
        var purge = OutboxStore.PurgeSql(new OutboxTableName(null, "OutboxMessages"), origin, Retention, 500);
        parameters = purge.GetArguments()
            .Select((value, index) => (Name: $"p{index}", Value: value))
            .ToDictionary(p => p.Name, p => p.Value);
        return string.Format(
            purge.Format.Trim(),
            parameters.Keys.Select(k => (object)$"@{k}").ToArray());
    }

    private static async Task<int> PurgeAsync(ServiceProvider provider, int batchSize, int maxBatches)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxStore>()
            .PurgeProcessedAsync(Retention, batchSize, maxBatches, CancellationToken.None);
    }

    private static async Task<List<Guid>> RemainingAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TestApplicationDbContext>()
            .OutboxMessages.AsNoTracking().Select(m => m.Id).ToListAsync();
    }

    private static async Task<Guid> SeedAsync(
        ServiceProvider provider,
        TimeSpan? processedAgo,
        TimeSpan? deadAgo = null,
        string? origin = "")
    {
        var now = DateTimeOffset.UtcNow;
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestApplicationDbContext>();
        var row = new OutboxMessage
        {
            TenantId = "tenant-retention",
            EventType = "RetentionTestEvent",
            Transport = OutboxTransports.Temporal,
            EntityId = Guid.CreateVersion7(),
            Payload = "{}",
            OccurredAt = now.AddDays(-40),
            NextAttemptAt = now.AddDays(-40),
            ProcessedAt = processedAgo is null ? null : now - processedAgo.Value,
            DeadAt = deadAgo is null ? null : now - deadAgo.Value,
            Origin = origin,
        };
        db.OutboxMessages.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    }

    private static ServiceProvider BuildProvider(string? suffix, string? database = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Temporal:TaskQueueSuffix"] = suffix })
            .Build();
        var name = database ?? Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<ITenantContext>(new TenantContext());
        services.AddDbContext<TestApplicationDbContext>(o =>
            o.UseInMemoryDatabase(name, SharedRoot));
        services.AddTransactionalOutbox<TestApplicationDbContext>(configuration);
        return services.BuildServiceProvider();
    }
}
