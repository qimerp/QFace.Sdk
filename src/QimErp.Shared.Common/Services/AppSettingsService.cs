using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using QimErp.Shared.Common.Database;
using QimErp.Shared.Common.Services.MultiTenancy;

namespace QimErp.Shared.Common.Services;

public abstract class AppSettingsService<TContext> : IAppSettingsService
    where TContext : ApplicationDbContext<TContext>
{
    protected readonly TContext _context;
    private readonly ILogger<AppSettingsService<TContext>> _logger;
    private readonly IMemoryCache _cache;
    private readonly IAppSettingsCacheVersionStore? _cacheVersionStore;
    private const string CacheKeyPrefix = "app_setting_";
    private const int CacheExpirationMinutes = 30;

    protected AppSettingsService(TContext context, ILogger<AppSettingsService<TContext>> logger, IMemoryCache cache)
        : this(context, logger, cache, null)
    {
    }

    protected AppSettingsService(
        TContext context,
        ILogger<AppSettingsService<TContext>> logger,
        IMemoryCache cache,
        IAppSettingsCacheVersionStore? cacheVersionStore)
    {
        _context = context;
        _logger = logger;
        _cache = cache;
        _cacheVersionStore = cacheVersionStore;
    }

    protected abstract DbSet<AppSetting> AppSettings { get; }

    private static string EffectiveCompanyId => CompanyContext.CurrentScope.EffectiveCompanyId;
    private string CurrentTenantKey => _context.CurrentTenantId ?? string.Empty;

    // IMemoryCache is per-process, so generation-based eviction is best-effort unless a shared IAppSettingsCacheVersionStore (e.g. Redis) is registered.
    private static readonly ConcurrentDictionary<string, long> TenantCacheGenerations = new();

    private Task<long> GetCacheVersionAsync(string tenantId) =>
        _cacheVersionStore is not null
            ? _cacheVersionStore.GetVersionAsync(tenantId)
            : Task.FromResult(TenantCacheGenerations.GetOrAdd(tenantId, 0));

    // Process-wide cache: the key must include tenant and company or one company's value is served to another.
    private static string BuildCacheKey(string tenantId, long generation, string companyId, string key) =>
        $"{CacheKeyPrefix}{tenantId}_g{generation}_{companyId}_{key}";

    private async Task<string> CacheKeyAsync(string key)
    {
        var tenantId = CurrentTenantKey;
        var generation = await GetCacheVersionAsync(tenantId);
        return BuildCacheKey(tenantId, generation, EffectiveCompanyId, key);
    }

    private async Task EvictCacheAfterWriteAsync(string companyId, IEnumerable<string> keys)
    {
        var tenantId = CurrentTenantKey;
        var generation = await GetCacheVersionAsync(tenantId);

        foreach (var key in keys)
        {
            _cache.Remove(BuildCacheKey(tenantId, generation, companyId, key));
        }

        if (_cacheVersionStore is not null)
        {
            await _cacheVersionStore.IncrementVersionAsync(tenantId);
        }
        else if (companyId.Length == 0)
        {
            TenantCacheGenerations.AddOrUpdate(tenantId, 1, (_, current) => current + 1);
        }
    }

    private IQueryable<AppSetting> Candidates(string companyId) =>
        AppSettings.Where(s => s.CompanyId == string.Empty || s.CompanyId == companyId);

    // Resolve against EffectiveCompanyId, never the read scope (it admits every visible company); a TenantOnly shared row wins.
    private static AppSetting? Resolve(IEnumerable<AppSetting> rows, string companyId)
    {
        var shared = rows.FirstOrDefault(s => s.CompanyId.Length == 0);

        if (companyId.Length == 0 || shared?.Scope == AppSettingScope.TenantOnly)
            return shared;

        return rows.FirstOrDefault(s => s.CompanyId == companyId) ?? shared;
    }

    public async Task<T?> GetSettingAsync<T>(string key, T? defaultValue = default)
    {
        var cacheKey = await CacheKeyAsync(key);

        if (_cache.TryGetValue(cacheKey, out T? cachedValue))
        {
            return cachedValue;
        }

        var companyId = EffectiveCompanyId;
        var setting = Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId);

        if (setting == null)
        {
            return defaultValue;
        }

        var value = setting.GetValue<T>();
        _cache.Set(cacheKey, value, TimeSpan.FromMinutes(CacheExpirationMinutes));

        return value ?? defaultValue;
    }

    public async Task<T?> ReadCommittedSettingAsync<T>(string key, T? defaultValue = default)
    {
        var cacheKey = await CacheKeyAsync(key);

        if (_cache.TryGetValue(cacheKey, out T? cachedValue))
        {
            return cachedValue;
        }

        if (!CanConnectForCommittedRead())
        {
            _logger.LogError("Database is not available; cannot read committed setting {Key}", key);
            throw new InvalidOperationException(
                $"Database is not available; cannot read committed setting '{key}'.");
        }

        var companyId = EffectiveCompanyId;
        var setting = Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId);

        if (setting == null)
        {
            return defaultValue;
        }

        var value = setting.GetValue<T>();
        _cache.Set(cacheKey, value, TimeSpan.FromMinutes(CacheExpirationMinutes));

        return value ?? defaultValue;
    }

    protected virtual bool CanConnectForCommittedRead() => _context.Database.CanConnect();

    public async Task<string?> GetStringSettingAsync(string key, string? defaultValue = null)
    {
        return await GetSettingAsync(key, defaultValue);
    }

    public async Task<string[]?> GetArraySettingAsync(string key, string[]? defaultValue = null)
    {
        return await GetSettingAsync<string[]>(key, defaultValue);
    }

    public async Task<Dictionary<string, object>?> GetObjectSettingAsync(string key, Dictionary<string, object>? defaultValue = null)
    {
        return await GetSettingAsync<Dictionary<string, object>>(key, defaultValue);
    }

    public async Task<bool> GetBooleanSettingAsync(string key, bool defaultValue = false)
    {
        var cacheKey = await CacheKeyAsync(key);
        if (_cache.TryGetValue(cacheKey, out bool cachedValue))
        {
            return cachedValue;
        }

        var companyId = EffectiveCompanyId;
        var setting = Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId);

        var value = setting?.GetBooleanValue() ?? defaultValue;
        _cache.Set(cacheKey, value, TimeSpan.FromMinutes(CacheExpirationMinutes));
        return value;
    }

    public async Task<int> GetIntSettingAsync(string key, int defaultValue = 0)
    {
        var cacheKey = await CacheKeyAsync(key);
        if (_cache.TryGetValue(cacheKey, out int cachedValue))
        {
            return cachedValue;
        }

        var companyId = EffectiveCompanyId;
        var setting = Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId);

        var value = setting?.GetIntValue() ?? defaultValue;
        _cache.Set(cacheKey, value, TimeSpan.FromMinutes(CacheExpirationMinutes));
        return value;
    }

    public async Task<decimal> GetDecimalSettingAsync(string key, decimal defaultValue = 0)
    {
        var cacheKey = await CacheKeyAsync(key);
        if (_cache.TryGetValue(cacheKey, out decimal cachedValue))
        {
            return cachedValue;
        }

        var companyId = EffectiveCompanyId;
        var setting = Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId);

        var value = setting?.GetDecimalValue() ?? defaultValue;
        _cache.Set(cacheKey, value, TimeSpan.FromMinutes(CacheExpirationMinutes));
        return value;
    }

    public async Task SetSettingAsync<T>(string key, T value, string category, string description)
    {
        var companyId = EffectiveCompanyId;

        if (companyId.Length > 0)
        {
            var authoritative = Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId: string.Empty);
            if (authoritative?.Scope == AppSettingScope.TenantOnly)
                throw new AppSettingScopeViolationException(
                    $"Setting '{key}' is tenant-only and cannot be overridden per company.");
        }

        var existingSetting = await AppSettings
            .FirstOrDefaultAsync(s => s.Key == key && s.CompanyId == companyId);

        if (existingSetting != null)
        {
            if (value is string stringValue)
                existingSetting.UpdateValue(stringValue);
            else if (value is string[] arrayValue)
                existingSetting.UpdateArrayValue(arrayValue);
            else
                existingSetting.UpdateObjectValue(value!);

            await _context.SaveChangesAsync();
        }
        else
        {
            AppSetting newSetting;
            if (value is string stringValue)
                newSetting = AppSetting.Create(key, stringValue, category);
            else if (value is string[] arrayValue)
                newSetting = AppSetting.CreateArray(key, arrayValue, category);
            else
                newSetting = AppSetting.CreateObject(key, value!, category);

            newSetting.WithDescription(description);

            await AppSettings.AddAsync(newSetting);

            if (companyId.Length > 0)
            {
                newSetting.WithCompanyId(companyId);
                await _context.SaveChangesAsync();
            }
            else
            {
                using (CompanyStampScope.EnterSharedAsTenantWideWriter($"Setting '{key}'"))
                    await _context.SaveChangesAsync();
            }
        }

        await EvictCacheAfterWriteAsync(companyId, [key]);

        _logger.LogInformation("Setting {Key} updated", key);
    }

    public async Task SetStringSettingAsync(string key, string value, string category, string description)
    {
        await SetSettingAsync(key, value, category, description);
    }

    public async Task SetArraySettingAsync(string key, string[] values, string category, string description)
    {
        await SetSettingAsync(key, values, category, description);
    }

    public async Task SetObjectSettingAsync(string key, object value, string category, string description)
    {
        await SetSettingAsync(key, value, category, description);
    }

    public async Task SetBooleanSettingAsync(string key, bool value, string category, string description)
    {
        await SetSettingAsync(key, value, category, description);
    }

    public async Task BulkSetSettingsAsync(Dictionary<string, object> settings, string category, string description = "")
    {
        if (settings == null || settings.Count == 0)
            return;

        var companyId = EffectiveCompanyId;
        var settingKeys = settings.Keys.ToList();

        if (companyId.Length > 0)
        {
            var candidateRows = await Candidates(companyId)
                .Where(s => settingKeys.Contains(s.Key))
                .ToListAsync();

            var violatingKeys = candidateRows
                .GroupBy(s => s.Key)
                .Where(g => Resolve(g, companyId: string.Empty)?.Scope == AppSettingScope.TenantOnly)
                .Select(g => g.Key)
                .ToList();

            if (violatingKeys.Count > 0)
            {
                throw new AppSettingScopeViolationException(
                    $"Setting(s) '{string.Join(", ", violatingKeys)}' are tenant-only and cannot be overridden per company.");
            }
        }

        var existingSettingsDict = (await AppSettings
                .Where(s => settingKeys.Contains(s.Key) && s.CompanyId == companyId)
                .ToListAsync())
            .ToDictionary(s => s.Key, s => s);

        foreach (var (key, value) in settings)
        {
            if (existingSettingsDict.TryGetValue(key, out var existingSetting))
            {
                if (value is string stringValue)
                    existingSetting.UpdateValue(stringValue);
                else if (value is string[] arrayValue)
                    existingSetting.UpdateArrayValue(arrayValue);
                else if (value is Dictionary<string, object> dictValue)
                    existingSetting.UpdateObjectValue(dictValue);
                else
                    existingSetting.UpdateObjectValue(value);

                if (!string.IsNullOrEmpty(description))
                    existingSetting.WithDescription(description);
            }
            else
            {
                AppSetting newSetting;
                if (value is string stringVal)
                    newSetting = AppSetting.Create(key, stringVal, category);
                else if (value is string[] arrayVal)
                    newSetting = AppSetting.CreateArray(key, arrayVal, category);
                else if (value is Dictionary<string, object> dictVal)
                    newSetting = AppSetting.CreateObject(key, dictVal, category);
                else
                    newSetting = AppSetting.CreateObject(key, value, category);

                if (!string.IsNullOrEmpty(description))
                    newSetting.WithDescription(description);

                if (companyId.Length > 0)
                    newSetting.WithCompanyId(companyId);

                await AppSettings.AddAsync(newSetting);
            }
        }

        if (companyId.Length > 0)
        {
            await _context.SaveChangesAsync();
        }
        else
        {
            using (CompanyStampScope.EnterSharedAsTenantWideWriter(
                       $"Setting(s) '{string.Join(", ", settingKeys)}'"))
                await _context.SaveChangesAsync();
        }

        await EvictCacheAfterWriteAsync(companyId, settingKeys);

        _logger.LogInformation("Bulk inserted/updated {Count} settings in category {Category}", settings.Count, category);
    }

    public async Task<List<AppSetting>> GetAllSettingsAsync(string? category = null)
    {
        var companyId = EffectiveCompanyId;
        var query = Candidates(companyId);

        if (!category.IsEmpty())
            query = query.Where(s => s.Category == category);

        var rows = await query.ToListAsync();

        return rows
            .GroupBy(s => s.Key)
            .Select(g => Resolve(g, companyId))
            .Where(s => s is not null)
            .Select(s => s!)
            .OrderBy(s => s.Category).ThenBy(s => s.Key)
            .ToList();
    }

    public async Task<AppSetting?> GetSettingEntityAsync(string key)
    {
        var companyId = EffectiveCompanyId;
        return Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId);
    }

    public async Task DeleteSettingAsync(string key)
    {
        var companyId = EffectiveCompanyId;

        // Exact match, never the resolve fallback: a company delete must not remove the shared row.
        var setting = await AppSettings.FirstOrDefaultAsync(s => s.Key == key && s.CompanyId == companyId);

        if (setting != null)
        {
            setting.MarkAsDeleted();
            await _context.SaveChangesAsync();
            await EvictCacheAfterWriteAsync(companyId, [key]);

            _logger.LogInformation("Setting {Key} deleted", key);
        }
    }

    public async Task<bool> SettingExistsAsync(string key)
    {
        var companyId = EffectiveCompanyId;
        return Resolve(await Candidates(companyId).Where(s => s.Key == key).ToListAsync(), companyId) is not null;
    }

    public async Task<bool> SettingExistsForCurrentCompanyAsync(string key)
    {
        var companyId = EffectiveCompanyId;
        return await AppSettings.AnyAsync(s => s.Key == key && s.CompanyId == companyId);
    }
}
