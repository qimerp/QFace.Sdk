namespace QimErp.Shared.Common.Services;

/// <summary>Central code generator; modules must not implement their own sequence logic.</summary>
public interface IEntityCodeService
{
    /// <summary>Atomically reserves the next code (no duplicates under concurrency); auto-creates a default config if none exists.</summary>
    Task<string> GenerateAsync(string tenantId, string entityType, CancellationToken ct = default);

    /// <summary>Atomically reserves count codes in one round-trip, returned in ascending sequence order.</summary>
    Task<string[]> GenerateBatchAsync(string tenantId, string entityType, int count, CancellationToken ct = default);

    /// <summary>Preview only, not reserved: the code may be taken by submit time, so callers must show a "not reserved" indicator.</summary>
    Task<string> SuggestAsync(string tenantId, string entityType, CancellationToken ct = default);

    /// <summary>Returns null when not configured.</summary>
    Task<EntityCodeConfig?> GetConfigAsync(string tenantId, string entityType, CancellationToken ct = default);

    Task UpsertConfigAsync(string tenantId, string entityType,
        string prefix, string separator, bool includeYear, int paddingWidth,
        CodeGenerationMode mode, CodeResetPeriod resetPeriod,
        CancellationToken ct = default);

    /// <summary>Advances the sequence past the highest existing manual code; call when switching Manual to Auto.</summary>
    Task<long> ReconcileManualToAutoAsync(string tenantId, string entityType,
        IEnumerable<string> existingCodes, CancellationToken ct = default);

    /// <summary>Entity types this module generates codes for; never includes another module's types.</summary>
    IReadOnlyCollection<string> GetKnownEntityTypes();

    Task<IReadOnlyList<EntityCodeConfig>> GetAllConfigsAsync(string tenantId, CancellationToken ct = default);

    /// <summary>Null or blank module returns every config.</summary>
    async Task<IReadOnlyList<EntityCodeConfig>> GetConfigsForModuleAsync(
        string tenantId, string? module, CancellationToken ct = default)
    {
        var all = await GetAllConfigsAsync(tenantId, ct);
        if (string.IsNullOrWhiteSpace(module))
            return all;

        var wanted = module.Trim();
        return all
            .Where(config => string.Equals(GetModuleFor(config.EntityType), wanted, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    string GetModuleFor(string entityType);

    Task<(bool IsValid, string? Error)> ValidateManualAsync(
        string tenantId, string entityType, string code, CancellationToken ct = default);

    /// <summary>Holds the code for ttl under reservationToken; pass validateFormat: false only when the caller validates elsewhere.</summary>
    Task<(bool Reserved, string? Error)> TryReserveManualAsync(
        string tenantId, string entityType, string code, string reservationToken, TimeSpan ttl,
        bool validateFormat = true, string? metadata = null, CancellationToken ct = default);

    Task ReleaseReservationAsync(
        string tenantId, string entityType, string code, string reservationToken,
        CancellationToken ct = default);

    /// <summary>Removes the hold after a successful create so the code can never be re-suggested as free.</summary>
    Task ConsumeReservationAsync(
        string tenantId, string entityType, string code, string reservationToken,
        CancellationToken ct = default);

    Task<bool> IsCodeReservedByOtherAsync(
        string tenantId, string entityType, string code, string? myToken = null,
        CancellationToken ct = default);
}
