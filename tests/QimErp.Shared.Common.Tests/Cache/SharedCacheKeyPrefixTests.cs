using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using QFace.Sdk.AI.Models;
using QFace.Sdk.AI.Providers;
using QFace.Sdk.AI.Services;
using QFace.Sdk.RedisCache.Extensions;
using QFace.Sdk.RedisCache.Services.Providers;
using QimErp.Shared.Common.Constants;
using QimErp.Shared.Common.Contracts;
using QimErp.Shared.Common.Integrations.GoogleWorkspace;
using QimErp.Shared.Common.Integrations.Microsoft365;
using QimErp.Shared.Common.Services.AI;
using QimErp.Shared.Common.Services.Auth;
using QimErp.Shared.Common.Services.Cache;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Services.TenantSetup;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.TenantSetup;
using QimErp.Shared.Common.Workflow;
using QimErp.Shared.Common.Workflow.Entities;
using Xunit;

namespace QimErp.Shared.Common.Tests.Cache;

public class SharedCacheKeyPrefixTests
{
    private const string TenantId = "cccccccc-cccc-cccc-cccc-cccccccccccc";

    [Fact]
    public async Task PrefixedService_ReadsModuleSnapshotWrittenByUnprefixedPlatform()
    {
        var redis = new InMemoryRedisProvider();
        using var platform = BuildService(redis, keyPrefix: "");
        using var coreHr = BuildService(redis, keyPrefix: "corehr:");

        await Shared(platform).SetAsync(
            SharedCacheKeys.TenantModuleSnapshot(Guid.Parse(TenantId)),
            new TenantModuleSnapshotEntry(1, [ModuleKeys.CoreHR, ModuleKeys.Workflow]),
            TimeSpan.FromDays(365));

        var access = new TenantModuleAccessService(Shared(coreHr), new HttpContextAccessor());

        (await access.IsModuleEnabledAsync(TenantId, ModuleKeys.Workflow)).Should().BeTrue();
        redis.Keys.Should().Contain(SharedCacheKeys.TenantModuleSnapshot(Guid.Parse(TenantId)));
        redis.Keys.Should().NotContain(k => k.StartsWith("corehr:"));
    }

    [Fact]
    public async Task PrefixedService_ReadsWorkflowConfigWrittenByUnprefixedPlatform()
    {
        var redis = new InMemoryRedisProvider();
        using var platform = BuildService(redis, keyPrefix: "");
        using var finance = BuildService(redis, keyPrefix: "accounting:");

        await Shared(platform).SetAsync(
            WorkflowDefinitionCacheKeys.Configuration(TenantId, "Accounting", "Invoice"),
            new EntityWorkflowConfig { EnableWorkflowForCreate = true, CreateWorkflowCode = "INV" },
            TimeSpan.FromDays(1));

        var configCache = new WorkflowConfigCacheService(
            Shared(finance), new TenantContext(), NullLogger<WorkflowConfigCacheService>.Instance);

        (await configCache.GetWorkflowCodeAsync("Accounting", "Invoice", "CREATE", TenantId)).Should().Be("INV");
    }

    [Fact]
    public async Task PrefixedService_ReadsPlatformAIConfigWrittenByUnprefixedPlatform()
    {
        var redis = new InMemoryRedisProvider();
        using var platform = BuildService(redis, keyPrefix: "");
        using var coreHr = BuildService(redis, keyPrefix: "corehr:");
        var seeded = new AIOptions();
        seeded.Anthropic.ApiKey = "platform-key";

        await Shared(platform).SetAsync(SharedCacheKeys.PlatformAIProviderConfig(), seeded, TimeSpan.FromDays(365));

        var provider = new CachedAIOptionsProvider(
            Microsoft.Extensions.Options.Options.Create(new AIOptions()),
            coreHr.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<CachedAIOptionsProvider>.Instance);

        (await provider.GetOptionsAsync()).Anthropic.ApiKey.Should().Be("platform-key");
    }

    [Fact]
    public async Task TenantAi_UsesExplicitPolicyAndNeverFallsBackToLegacyDefaults()
    {
        var redis = new InMemoryRedisProvider();
        using var platform = BuildService(redis, keyPrefix: "");
        using var consumer = BuildService(redis, keyPrefix: "corehr:", tenantId: TenantId);
        var shared = Shared(platform);
        var local = new AIOptions();
        local.OpenAI.ApiKey = "legacy-local";
        var legacy = new AIOptions();
        legacy.OpenAI.ApiKey = "legacy-global";
        var managed = new AIOptions();
        managed.OpenAI.ApiKey = "operator-default";
        var overridden = new AIOptions();
        overridden.OpenAI.ApiKey = "tenant-override";
        var lifetime = TimeSpan.FromMinutes(5);
        await shared.SetAsync(SharedCacheKeys.PlatformAIProviderConfig(), legacy, lifetime);
        await shared.SetAsync(SharedCacheKeys.OperatorAIProviderConfig(), managed, lifetime);

        var provider = new CachedAIOptionsProvider(
            Microsoft.Extensions.Options.Options.Create(local), consumer.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<CachedAIOptionsProvider>.Instance);
        Func<Task> resolve = () => provider.GetOptionsAsync();

        await resolve.Should().ThrowAsync<InvalidOperationException>();
        var key = SharedCacheKeys.TenantAIEffectivePolicy(TenantId);
        await shared.SetAsync(key, new TenantAIEffectivePolicy(true, null), lifetime);
        await resolve.Should().ThrowAsync<InvalidOperationException>();
        await shared.SetAsync(key, new TenantAIEffectivePolicy(true, false), lifetime);
        (await provider.GetOptionsAsync()).OpenAI.ApiKey.Should().Be("operator-default");

        await shared.SetAsync(key, new TenantAIEffectivePolicy(true, true), lifetime);
        await resolve.Should().ThrowAsync<InvalidOperationException>();
        await shared.SetAsync(SharedCacheKeys.TenantAIProviderConfig(TenantId), overridden, lifetime);
        (await provider.GetOptionsAsync()).OpenAI.ApiKey.Should().Be("tenant-override");

        await shared.SetAsync(key, new TenantAIEffectivePolicy(false, true), lifetime);
        await resolve.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(null, "AI drafting is not enabled for this workspace.")]
    [InlineData("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", "Conflicting workspace context for AI drafting.")]
    public async Task TenantAi_TreatsAmbientWorkerScopesAsTenantRequests(string? actorTenant, string message)
    {
        var redis = new InMemoryRedisProvider();
        using var consumer = BuildService(redis, keyPrefix: "corehr:", tenantId: actorTenant,
            ambientTenant: TenantId);
        var local = new AIOptions();
        local.OpenAI.ApiKey = "legacy-local";
        var provider = new CachedAIOptionsProvider(
            Microsoft.Extensions.Options.Options.Create(local), consumer.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<CachedAIOptionsProvider>.Instance);

        Func<Task> resolve = () => provider.GetOptionsAsync();

        await resolve.Should().ThrowAsync<InvalidOperationException>().WithMessage(message);
    }

    [Theory]
    [InlineData("Anthropic", null)]
    [InlineData(null, "alternate-model")]
    public async Task BoundTenantAi_RejectsProviderAndModelOverrides(string? provider, string? model)
    {
        var options = new AIOptions();
        options.OpenAI.ApiKey = "selected-key";
        options.Anthropic.ApiKey = "unselected-key";
        var bound = options.BindToTenantProvider();
        bound.Anthropic.ApiKey.Should().BeEmpty();
        options.Anthropic.ApiKey.Should().Be("unselected-key");
        var source = new Mock<IAIOptionsProvider>();
        source.Setup(p => p.GetOptionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(bound);
        var registered = new Mock<ILLMProvider>();
        registered.SetupGet(p => p.ProviderName).Returns("OpenAI");
        var factory = new LLMProviderFactory([registered.Object], Microsoft.Extensions.Options.Options.Create(options),
            NullLogger<LLMProviderFactory>.Instance);
        var llm = new LLMService(factory, source.Object, NullLogger<LLMService>.Instance);
        Func<Task> generate = () => llm.GenerateChatCompletionAsync(new LLMRequest { Provider = provider, Model = model });

        await generate.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("The requested provider or model is not configured for this workspace.");
        registered.Verify(p => p.GenerateChatCompletionAsync(It.IsAny<LLMRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("https://ai.example.test/v1", "ai.example.test", true)]
    [InlineData("https://ai.example.test/v1", null, false)]
    [InlineData("https://unapproved.example.test/v1", "ai.example.test", false)]
    [InlineData("http://ai.example.test/v1", "ai.example.test", false)]
    [InlineData("https://ai.example.test:8443/v1", "ai.example.test", false)]
    [InlineData("https://ai.example.test/v1?ignored=true", "ai.example.test", false)]
    [InlineData("https://127.0.0.1/v1", "ai.example.test", false)]
    public async Task ManagedOllama_KeepsCredentialsInItsOwnValidatedTransport(string origin, string? allowedHost, bool allowed)
    {
        var options = new AIOptions { DefaultLLMProvider = "Ollama" };
        options.OpenAI.ApiKey = "managed-key";
        options.OpenAI.BaseUrl = origin;
        var source = new Mock<IAIOptionsProvider>();
        source.Setup(p => p.GetOptionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(options);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ManagedOllama:AllowedHosts:0"] = allowedHost }).Build();
        var ollama = new OllamaProvider(source.Object, configuration);
        var openAI = new OpenAIProvider(source.Object, NullLogger<OpenAIProvider>.Instance);

        (await ollama.IsAvailableAsync()).Should().Be(allowed);
        (await openAI.IsAvailableAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task PrivateKeys_StayNamespacedPerService()
    {
        var redis = new InMemoryRedisProvider();
        using var coreHr = BuildService(redis, keyPrefix: "corehr:");
        using var finance = BuildService(redis, keyPrefix: "accounting:");
        var privateKey = $"qface:qimerp:{TenantId}:hr:employee_1";

        await Private(coreHr).SetAsync(privateKey, "corehr-value", TimeSpan.FromMinutes(5));

        redis.Keys.Should().Equal($"corehr:{privateKey}");
        (await Private(finance).GetAsync<string>(privateKey)).Should().BeNull();
        (await Private(coreHr).GetAsync<string>(privateKey)).Should().Be("corehr-value");
    }

    [Theory]
    [InlineData(typeof(TenantModuleAccessService))]
    [InlineData(typeof(TenantPluginAccessService))]
    [InlineData(typeof(WorkflowConfigCacheService))]
    [InlineData(typeof(WorkflowDefinitionProvider))]
    [InlineData(typeof(WorkflowDefinitionCacheWriter))]
    [InlineData(typeof(Microsoft365ConnectionResolver))]
    [InlineData(typeof(GoogleCalendarClient))]
    public void SharedKeyConsumers_DependOnSharedCacheOnly(Type consumer)
    {
        var cacheParameters = consumer
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType)
            .Where(t => typeof(ICacheService).IsAssignableFrom(t))
            .ToList();

        cacheParameters.Should().NotBeEmpty();
        cacheParameters.Should().OnlyContain(t => t == typeof(ISharedDistributedCacheService));
    }

    private static ServiceProvider BuildService(InMemoryRedisProvider redis, string keyPrefix, string? tenantId = null, string? ambientTenant = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RedisCache:KeyPrefix"] = keyPrefix })
            .Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddRedisCache(configuration);
        services.AddSingleton<IRedisProvider>(redis);
        services.AddScoped<IDistributedCacheService, RedisCacheService>();
        services.AddScoped<ISharedDistributedCacheService, SharedRedisCacheService>();
        if (tenantId is not null)
        {
            var currentUser = new Mock<ICurrentUserService>();
            currentUser.Setup(actor => actor.GetTenantId()).Returns(tenantId);
            services.AddSingleton(currentUser.Object);
        }

        if (ambientTenant is not null)
        {
            var tenantContext = new Mock<ITenantContext>();
            tenantContext.SetupGet(scope => scope.TenantId).Returns(ambientTenant);
            services.AddSingleton(tenantContext.Object);
        }

        return services.BuildServiceProvider();
    }

    private static ISharedDistributedCacheService Shared(ServiceProvider sp) =>
        sp.GetRequiredService<ISharedDistributedCacheService>();

    private static IDistributedCacheService Private(ServiceProvider sp) =>
        sp.GetRequiredService<IDistributedCacheService>();

    private sealed class InMemoryRedisProvider : IRedisProvider
    {
        private readonly Dictionary<string, object?> _store = new(StringComparer.Ordinal);

        public IReadOnlyCollection<string> Keys => _store.Keys;

        public Task<T> GetAsync<T>(string key) =>
            Task.FromResult(_store.TryGetValue(key, out var v) ? (T)v! : default!);

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null)
        {
            _store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> RemoveAsync(string key) => Task.FromResult(_store.Remove(key));
        public Task<bool> ExistsAsync(string key) => Task.FromResult(_store.ContainsKey(key));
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
