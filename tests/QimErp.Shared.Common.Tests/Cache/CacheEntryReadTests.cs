using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using QFace.Sdk.RedisCache.Models;
using QFace.Sdk.RedisCache.Services;
using QFace.Sdk.RedisCache.Services.Providers;
using RedisCacheService = QimErp.Shared.Common.Services.Cache.RedisCacheService;
using SdkRedisCacheService = QFace.Sdk.RedisCache.Services.RedisCacheService;
using QimErp.Shared.Common.Contracts;
using QimErp.Shared.Common.Services.Cache;
using QimErp.Shared.Common.Tests.TenantSetup;
using Xunit;

namespace QimErp.Shared.Common.Tests.Cache;

public class CacheEntryReadTests
{
    private const string Key = "qface:qimerp:test:key";
    private static readonly TenantModuleSnapshotEntry Snapshot = new(1, ["CoreHR"]);

    [Fact]
    public async Task Hit_WhenValuePresent()
    {
        var redis = new Mock<IRedisCacheService>();
        redis.Setup(r => r.GetAsync<TenantModuleSnapshotEntry>(Key)).ReturnsAsync(Snapshot);

        var read = await Service(redis).ReadEntryAsync<TenantModuleSnapshotEntry>(Key);

        read.Status.Should().Be(CacheReadStatus.Hit);
        read.Value.Should().Be(Snapshot);
    }

    [Fact]
    public async Task Miss_WhenKeyAbsent()
    {
        var redis = new Mock<IRedisCacheService>();
        redis.Setup(r => r.GetAsync<TenantModuleSnapshotEntry>(Key)).ReturnsAsync((TenantModuleSnapshotEntry)null!);
        redis.Setup(r => r.ExistsAsync(Key)).ReturnsAsync(false);

        (await Service(redis).ReadEntryAsync<TenantModuleSnapshotEntry>(Key)).Status.Should().Be(CacheReadStatus.Miss);
    }

    [Fact]
    public async Task Unavailable_WhenReadThrows()
    {
        var redis = new Mock<IRedisCacheService>();
        redis.Setup(r => r.GetAsync<TenantModuleSnapshotEntry>(Key)).ThrowsAsync(new TimeoutException());

        var service = Service(redis);

        (await service.ReadEntryAsync<TenantModuleSnapshotEntry>(Key)).Status.Should().Be(CacheReadStatus.Unavailable);
        (await service.GetAsync<TenantModuleSnapshotEntry>(Key)).Should().BeNull();
    }

    [Fact]
    public async Task Unavailable_WhenKeyExistsButCannotBeDecoded()
    {
        var redis = new Mock<IRedisCacheService>();
        redis.Setup(r => r.GetAsync<TenantModuleSnapshotEntry>(Key)).ReturnsAsync((TenantModuleSnapshotEntry)null!);
        redis.Setup(r => r.ExistsAsync(Key)).ReturnsAsync(true);

        (await Service(redis).ReadEntryAsync<TenantModuleSnapshotEntry>(Key)).Status.Should().Be(CacheReadStatus.Unavailable);
    }

    [Fact]
    public async Task Miss_WhenCacheDisabled()
    {
        var redis = new Mock<IRedisCacheService>(MockBehavior.Strict);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RedisCache:Enabled"] = "false" })
            .Build();

        var read = await new RedisCacheService(redis.Object, NullLogger<RedisCacheService>.Instance, configuration)
            .ReadEntryAsync<TenantModuleSnapshotEntry>(Key);

        read.Status.Should().Be(CacheReadStatus.Miss);
    }

    [Fact]
    public async Task NonReaderCache_ReportsNullAsMiss_AndValueAsHit()
    {
        var cache = new InMemoryDistributedCacheService();

        (await cache.ReadEntryAsync<TenantModuleSnapshotEntry>(Key)).Status.Should().Be(CacheReadStatus.Miss);

        await cache.SetAsync(Key, Snapshot, expiration: null);

        var read = await cache.ReadEntryAsync<TenantModuleSnapshotEntry>(Key);
        read.Status.Should().Be(CacheReadStatus.Hit);
        read.Value.Should().Be(Snapshot);
    }

    [Fact]
    public async Task DisabledCache_LogsErrorAtStartup()
    {
        var logger = new QimErp.Shared.Common.Tests.Workflow.WorkflowModuleApprovalGateTests.CapturingLogger<RedisCacheDisabledStartupCheck>();

        await new RedisCacheDisabledStartupCheck(logger).StartAsync(default);

        logger.Entries.Should().ContainSingle()
            .Which.Level.Should().Be(Microsoft.Extensions.Logging.LogLevel.Error);
    }

    [Fact]
    public async Task GetAsync_Miss_UsesSingleRoundTrip_WithoutExistsAsync()
    {
        var provider = new CountingProbeProvider();
        var sdkCache = new SdkRedisCacheService(
            provider,
            Microsoft.Extensions.Options.Options.Create(new RedisCacheOptions()),
            NullLogger<SdkRedisCacheService>.Instance);
        var logger = new QimErp.Shared.Common.Tests.Workflow.WorkflowModuleApprovalGateTests.CapturingLogger<RedisCacheService>();
        var service = new RedisCacheService(sdkCache, logger, new ConfigurationBuilder().Build());

        var result = await service.GetAsync<TenantModuleSnapshotEntry>(Key);

        result.Should().BeNull();
        provider.ProbeCalls.Should().Be(1);
        provider.ExistsCalls.Should().Be(0);
        provider.GetCalls.Should().Be(0);
        logger.Entries.Should().ContainSingle(e => e.Message.Contains("Cache miss"));
    }

    [Fact]
    public async Task GetAsync_NullSentinelHit_UsesSingleRoundTrip_AndLogsHit()
    {
        var provider = new CountingProbeProvider();
        provider.Seed(Key, RedisReadOutcome.Found, null);
        var sdkCache = new SdkRedisCacheService(
            provider,
            Microsoft.Extensions.Options.Options.Create(new RedisCacheOptions()),
            NullLogger<SdkRedisCacheService>.Instance);
        var logger = new QimErp.Shared.Common.Tests.Workflow.WorkflowModuleApprovalGateTests.CapturingLogger<RedisCacheService>();
        var service = new RedisCacheService(sdkCache, logger, new ConfigurationBuilder().Build());

        var result = await service.GetAsync<TenantModuleSnapshotEntry>(Key);

        result.Should().BeNull();
        provider.ProbeCalls.Should().Be(1);
        provider.ExistsCalls.Should().Be(0);
        logger.Entries.Should().ContainSingle(e => e.Message.Contains("Cache hit"));
    }

    [Fact]
    public async Task ReadEntryAsync_Miss_And_Unreadable_UseSingleRoundTrip_WithoutExistsAsync()
    {
        var provider = new CountingProbeProvider();
        provider.Seed("corrupt", RedisReadOutcome.Unreadable, null);
        provider.Seed(Key, RedisReadOutcome.Found, Snapshot);
        var sdkCache = new SdkRedisCacheService(
            provider,
            Microsoft.Extensions.Options.Options.Create(new RedisCacheOptions()),
            NullLogger<SdkRedisCacheService>.Instance);
        var service = new RedisCacheService(sdkCache, NullLogger<RedisCacheService>.Instance, new ConfigurationBuilder().Build());

        var miss = await service.ReadEntryAsync<TenantModuleSnapshotEntry>("absent");
        var corrupt = await service.ReadEntryAsync<TenantModuleSnapshotEntry>("corrupt");
        var hit = await service.ReadEntryAsync<TenantModuleSnapshotEntry>(Key);

        miss.Status.Should().Be(CacheReadStatus.Miss);
        corrupt.Status.Should().Be(CacheReadStatus.Unavailable);
        hit.Status.Should().Be(CacheReadStatus.Hit);
        hit.Value.Should().Be(Snapshot);
        provider.ProbeCalls.Should().Be(3);
        provider.ExistsCalls.Should().Be(0);
        provider.GetCalls.Should().Be(0);
    }

    private static RedisCacheService Service(Mock<IRedisCacheService> redis) =>
        new(redis.Object, NullLogger<RedisCacheService>.Instance, new ConfigurationBuilder().Build());

    private sealed class CountingProbeProvider : IRedisProvider, IRedisValueProbe
    {
        private readonly Dictionary<string, (RedisReadOutcome Outcome, object? Value)> _store = new(StringComparer.Ordinal);

        public int ProbeCalls { get; private set; }
        public int GetCalls { get; private set; }
        public int ExistsCalls { get; private set; }

        public void Seed(string key, RedisReadOutcome outcome, object? value) => _store[key] = (outcome, value);

        public async Task<(bool Found, T Value)> TryGetAsync<T>(string key)
        {
            var (outcome, value) = await ProbeAsync<T>(key);
            return outcome == RedisReadOutcome.Found ? (true, value) : (false, default!);
        }

        public Task<(RedisReadOutcome Outcome, T Value)> ProbeAsync<T>(string key)
        {
            ProbeCalls++;
            if (!_store.TryGetValue(key, out var entry))
                return Task.FromResult((RedisReadOutcome.Missing, default(T)!));

            return Task.FromResult((entry.Outcome, entry.Value is T typed ? typed : default!));
        }

        public Task<T> GetAsync<T>(string key)
        {
            GetCalls++;
            throw new InvalidOperationException("GetAsync should not be called when IRedisValueProbe is implemented.");
        }

        public Task<bool> ExistsAsync(string key)
        {
            ExistsCalls++;
            throw new InvalidOperationException("ExistsAsync should not be called when IRedisValueProbe is implemented.");
        }

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null) => Task.CompletedTask;
        public Task<bool> RemoveAsync(string key) => Task.FromResult(false);
        public Task<Dictionary<string, T>> GetManyAsync<T>(params string[] keys) => throw new NotSupportedException();
        public Task SetManyAsync<T>(Dictionary<string, T> items, TimeSpan? expiration = null) => throw new NotSupportedException();
        public Task RemoveManyAsync(params string[] keys) => throw new NotSupportedException();
        public Task<long> RemoveByPatternAsync(string pattern) => throw new NotSupportedException();
        public Task<bool> SetIfNotExistsAsync<T>(string key, T value, TimeSpan? expiration = null) => throw new NotSupportedException();
        public Task<TimeSpan?> GetTimeToLiveAsync(string key) => throw new NotSupportedException();
        public Task<bool> ExtendExpirationAsync(string key, TimeSpan expiration) => throw new NotSupportedException();
        public Task<T> HashGetAsync<T>(string key, string field) => throw new NotSupportedException();
        public Task<bool> HashSetAsync<T>(string key, string field, T value) => throw new NotSupportedException();
        public Task<Dictionary<string, T>> HashGetAllAsync<T>(string key) => throw new NotSupportedException();
        public Task<long> ListPushAsync<T>(string key, T value) => throw new NotSupportedException();
        public Task<T> ListPopAsync<T>(string key) => throw new NotSupportedException();
        public Task<List<T>> ListGetRangeAsync<T>(string key, long start, long stop) => throw new NotSupportedException();
        public Task<bool> SetAddAsync<T>(string key, T value) => throw new NotSupportedException();
        public Task<bool> SetContainsAsync<T>(string key, T value) => throw new NotSupportedException();
        public Task<List<T>> SetGetAllAsync<T>(string key) => throw new NotSupportedException();
    }
}
