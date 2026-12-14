using System.Collections.Concurrent;

namespace QimErp.Shared.Common.Services;

/// <summary>Tracks per-tenant cache invalidation versions for <see cref="AppSettingsService{TContext}"/>; replace with a Redis-backed store for immediate cross-replica invalidation.</summary>
public interface IAppSettingsCacheVersionStore
{
    Task<long> GetVersionAsync(string tenantId, CancellationToken ct = default);
    Task<long> IncrementVersionAsync(string tenantId, CancellationToken ct = default);
}

public sealed class InMemoryAppSettingsCacheVersionStore : IAppSettingsCacheVersionStore
{
    private readonly ConcurrentDictionary<string, long> _versions = new();

    public Task<long> GetVersionAsync(string tenantId, CancellationToken ct = default) =>
        Task.FromResult(_versions.GetOrAdd(tenantId ?? string.Empty, 0));

    public Task<long> IncrementVersionAsync(string tenantId, CancellationToken ct = default) =>
        Task.FromResult(_versions.AddOrUpdate(tenantId ?? string.Empty, 1, (_, current) => current + 1));
}
