using System.Reflection;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using QFace.Sdk.RedisCache.Models;
using QFace.Sdk.RedisCache.Services.Providers;
using StackExchange.Redis;
using Xunit;

namespace QFace.Sdk.RedisCache.Tests;

public class StackExchangeRedisProviderTests
{
    [Fact]
    public void DescribeEndpoints_OmitsPasswordAndUser()
    {
        var options = ConfigurationOptions.Parse("redis.example.com:6380,user=svc,password=s3cr3t-value,ssl=true");

        var described = StackExchangeRedisProvider.DescribeEndpoints(options);

        described.Should().Contain("redis.example.com:6380");
        described.Should().NotContain("s3cr3t-value");
        described.Should().NotContainEquivalentOf("password");
        described.Should().NotContain("svc");
    }

    [Fact]
    public void DescribeEndpoints_ListsEveryEndpoint()
    {
        var options = ConfigurationOptions.Parse("a.example.com:6379,b.example.com:6379,password=x");

        StackExchangeRedisProvider.DescribeEndpoints(options)
            .Should().Be("a.example.com:6379,b.example.com:6379");
    }

    [Fact]
    public void Constructor_NeverLogsTheConnectionStringCredentials()
    {
        var logger = new CapturingLogger();
        var options = new StackExchangeOptions
        {
            ConnectionString = "127.0.0.1:1,user=svc-user,password=s3cr3t-value",
            AbortOnConnectFail = false,
            ConnectTimeout = 100,
        };

        _ = new StackExchangeRedisProvider(options, logger);

        logger.Messages.Should().NotBeEmpty();
        logger.Messages.Should().AllSatisfy(m =>
        {
            m.Should().NotContain("s3cr3t-value");
            m.Should().NotContain("svc-user");
            m.Should().NotContainEquivalentOf("password");
        });
        logger.Messages.Should().Contain(m => m.Contains("127.0.0.1:1"));
    }

    [Fact]
    public async Task SetManyAsync_WithExpiration_UsesBatchedAtomicStringSetWithExpiry_NeverSeparateKeyExpire()
    {
        var batchProxy = DispatchProxy.Create<IBatch, RecordingBatchProxy>();
        var batchRecorder = (RecordingBatchProxy)(object)batchProxy;

        var dbProxy = DispatchProxy.Create<IDatabase, RecordingDatabaseProxy>();
        var dbRecorder = (RecordingDatabaseProxy)(object)dbProxy;
        dbRecorder.BatchToReturn = batchProxy;

        var connProxy = DispatchProxy.Create<IConnectionMultiplexer, StubConnectionProxy>();
        var provider = new StackExchangeRedisProvider(
            new StackExchangeOptions { ConnectionString = "localhost:6379" },
            connProxy,
            dbProxy,
            new CapturingLogger());

        var ttl = TimeSpan.FromMinutes(10);
        await provider.SetManyAsync(new Dictionary<string, string>
        {
            ["k1"] = "v1",
            ["k2"] = "v2"
        }, ttl);

        dbRecorder.BatchCreatedCount.Should().Be(1);
        dbRecorder.MsetCallCount.Should().Be(0, "MSET without TTL must not be used when expiration is requested");
        dbRecorder.KeyExpireCallCount.Should().Be(0, "separate KeyExpireAsync can leave immortal keys on partial failure");
        batchRecorder.Executed.Should().BeTrue();
        batchRecorder.Sets.Should().HaveCount(2);
        batchRecorder.Sets.Should().Contain(x => x.Key == "k1" && x.Value == "v1" && x.Expiry == ttl);
        batchRecorder.Sets.Should().Contain(x => x.Key == "k2" && x.Value == "v2" && x.Expiry == ttl);
    }

    [Fact]
    public async Task SetManyAsync_WithoutExpiration_UsesBulkStringSet()
    {
        var dbProxy = DispatchProxy.Create<IDatabase, RecordingDatabaseProxy>();
        var dbRecorder = (RecordingDatabaseProxy)(object)dbProxy;
        var connProxy = DispatchProxy.Create<IConnectionMultiplexer, StubConnectionProxy>();
        var provider = new StackExchangeRedisProvider(
            new StackExchangeOptions { ConnectionString = "localhost:6379" },
            connProxy,
            dbProxy,
            new CapturingLogger());

        await provider.SetManyAsync(new Dictionary<string, string> { ["k1"] = "v1" }, expiration: null);

        dbRecorder.MsetCallCount.Should().Be(1);
        dbRecorder.BatchCreatedCount.Should().Be(0);
    }

    private sealed class CapturingLogger : ILogger<StackExchangeRedisProvider>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception) + (exception is null ? "" : " " + exception));
    }

    public class StubConnectionProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => null;
    }

    public class RecordingDatabaseProxy : DispatchProxy
    {
        public IBatch? BatchToReturn { get; set; }
        public int BatchCreatedCount { get; private set; }
        public int MsetCallCount { get; private set; }
        public int KeyExpireCallCount { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IDatabase.CreateBatch))
            {
                BatchCreatedCount++;
                return BatchToReturn;
            }

            if (targetMethod?.Name == nameof(IDatabase.StringSetAsync) &&
                args is { Length: >= 1 } &&
                args[0] is KeyValuePair<RedisKey, RedisValue>[])
            {
                MsetCallCount++;
                return Task.FromResult(true);
            }

            if (targetMethod?.Name == nameof(IDatabase.KeyExpireAsync))
            {
                KeyExpireCallCount++;
                return Task.FromResult(true);
            }

            throw new NotSupportedException($"Unexpected IDatabase call: {targetMethod?.Name}");
        }
    }

    public class RecordingBatchProxy : DispatchProxy
    {
        public bool Executed { get; private set; }
        public List<(string Key, string Value, TimeSpan? Expiry)> Sets { get; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IBatch.Execute))
            {
                Executed = true;
                return null;
            }

            if (targetMethod?.Name == nameof(IBatch.StringSetAsync) && args is { Length: >= 3 })
            {
                var key = ((RedisKey)args[0]!).ToString();
                var value = ((RedisValue)args[1]!).ToString();
                var expiry = (TimeSpan?)args[2];
                Sets.Add((key, value, expiry));
                return Task.FromResult(true);
            }

            throw new NotSupportedException($"Unexpected IBatch call: {targetMethod?.Name}");
        }
    }
}
