using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.Outbox.Transports;

namespace QimErp.Shared.Common.Outbox;

public sealed class OutboxStore
{
    private readonly DbContext _db;
    private readonly ILogger<OutboxStore> _logger;
    private readonly InProcessEventTypeCatalog? _inProcessTypes;
    private readonly OutboxOrigin _origin;
    private readonly OutboxTableName _table;

    internal OutboxStore(
        DbContext db,
        ILogger<OutboxStore> logger,
        InProcessEventTypeCatalog? inProcessTypes,
        OutboxOrigin origin)
    {
        _db = db;
        _logger = logger;
        _inProcessTypes = inProcessTypes;
        _origin = origin;
        var entity = db.Model.FindEntityType(typeof(OutboxMessage));
        _table = new OutboxTableName(entity?.GetSchema(), entity?.GetTableName() ?? "OutboxMessages");
    }

    public async Task<List<OutboxMessage>> ClaimAsync(
        string node,
        int batchSize,
        TimeSpan lease,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var lockedUntil = now + lease;
        var known = _inProcessTypes?.KnownEventTypes();

        if (CanUsePostgresClaim())
        {
            try
            {
                return await ClaimWithSqlAsync(node, batchSize, lease, known, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PostgreSQL outbox claim failed. Node={Node}, Origin={Origin}", node, _origin.Value);
                throw;
            }
        }

        return await ClaimWithLinqAsync(node, batchSize, now, lockedUntil, known, cancellationToken);
    }

    /// <summary>Pending in-process EventTypes this process cannot deserialize and therefore never claims, with row counts; at most 100 types.</summary>
    public async Task<IReadOnlyList<OutboxUnclaimableEventType>> ListUnclaimableEventTypesAsync(CancellationToken cancellationToken)
    {
        var known = _inProcessTypes?.KnownEventTypes();
        if (known is null)
            return [];

        var rows = await _db.Set<OutboxMessage>().OwnedBy(_origin)
            .Where(m => m.ProcessedAt == null
                        && m.DeadAt == null
                        && m.Transport == OutboxTransports.InProcess
                        && !known.Contains(m.EventType.ToLower()))
            .GroupBy(m => m.EventType)
            .Select(g => new { EventType = g.Key, Count = g.Count() })
            .OrderBy(t => t.EventType)
            .Take(100)
            .ToListAsync(cancellationToken);

        return rows.Select(r => new OutboxUnclaimableEventType(r.EventType, r.Count)).ToList();
    }

    public async Task MarkProcessedAsync(Guid id, CancellationToken cancellationToken)
    {
        if (CanUseExecuteUpdate())
        {
            await _db.Set<OutboxMessage>()
                .Where(m => m.Id == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.ProcessedAt, DateTimeOffset.UtcNow)
                    .SetProperty(m => m.LockedUntil, (DateTimeOffset?)null)
                    .SetProperty(m => m.LockedBy, (string?)null)
                    .SetProperty(m => m.LastError, (string?)null),
                    cancellationToken);
            return;
        }

        var row = await _db.Set<OutboxMessage>().FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (row is null) return;
        row.ProcessedAt = DateTimeOffset.UtcNow;
        row.LockedUntil = null;
        row.LockedBy = null;
        row.LastError = null;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ScheduleRetryAsync(
        Guid id,
        int attempts,
        string error,
        DateTimeOffset next,
        bool dead,
        CancellationToken cancellationToken)
    {
        var truncated = Truncate(error, 2000);
        if (CanUseExecuteUpdate())
        {
            await _db.Set<OutboxMessage>()
                .Where(m => m.Id == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.Attempts, attempts)
                    .SetProperty(m => m.LastError, truncated)
                    .SetProperty(m => m.NextAttemptAt, next)
                    .SetProperty(m => m.LockedUntil, (DateTimeOffset?)null)
                    .SetProperty(m => m.LockedBy, (string?)null)
                    .SetProperty(m => m.DeadAt, dead ? DateTimeOffset.UtcNow : (DateTimeOffset?)null),
                    cancellationToken);
            return;
        }

        var row = await _db.Set<OutboxMessage>().FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (row is null) return;
        row.Attempts = attempts;
        row.LastError = truncated;
        row.NextAttemptAt = next;
        row.LockedUntil = null;
        row.LockedBy = null;
        row.DeadAt = dead ? DateTimeOffset.UtcNow : null;
        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Deletes this origin's processed, non-dead rows older than <paramref name="retention"/>, at most <paramref name="maxBatches"/> batches; returns the number deleted.</summary>
    public async Task<int> PurgeProcessedAsync(
        TimeSpan retention,
        int batchSize,
        int maxBatches,
        CancellationToken cancellationToken)
    {
        if (retention <= TimeSpan.Zero || batchSize <= 0 || maxBatches <= 0)
            return 0;

        var total = 0;
        for (var batch = 0; batch < maxBatches; batch++)
        {
            var deleted = CanUsePostgresClaim()
                ? await _db.Database.ExecuteSqlAsync(PurgeSql(_table, _origin, retention, batchSize), cancellationToken)
                : await PurgeWithLinqAsync(retention, batchSize, cancellationToken);

            total += deleted;
            if (deleted < batchSize)
                break;
        }

        return total;
    }

    internal static FormattableString PurgeSql(OutboxTableName table, OutboxOrigin origin, TimeSpan retention, int batchSize)
    {
        var originFilter = origin.IsDeployed
            ? "(\"Origin\" = {2} OR \"Origin\" IS NULL)"
            : "\"Origin\" = {2}";
        return FormattableStringFactory.Create(
            $$"""
            DELETE FROM {{table}}
             WHERE "Id" IN (
                   SELECT "Id" FROM {{table}}
                    WHERE "ProcessedAt" IS NOT NULL
                      AND "DeadAt" IS NULL
                      AND "ProcessedAt" < now() - ({0} * interval '1 second')
                      AND {{originFilter}}
                    LIMIT {1}
                    FOR UPDATE SKIP LOCKED)
            """,
            retention.TotalSeconds,
            batchSize,
            origin.Value);
    }

    private async Task<int> PurgeWithLinqAsync(TimeSpan retention, int batchSize, CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow - retention;
        var rows = await _db.Set<OutboxMessage>().OwnedBy(_origin)
            .Where(m => m.ProcessedAt != null && m.DeadAt == null && m.ProcessedAt < cutoff)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return 0;

        _db.Set<OutboxMessage>().RemoveRange(rows);
        await _db.SaveChangesAsync(cancellationToken);
        return rows.Count;
    }

    private bool CanUsePostgresClaim()
    {
        var provider = _db.Database.ProviderName ?? string.Empty;
        return _db.Database.IsRelational()
               && provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase);
    }

    private bool CanUseExecuteUpdate() => _db.Database.IsRelational();

    private async Task<List<OutboxMessage>> ClaimWithSqlAsync(
        string node,
        int batchSize,
        TimeSpan lease,
        IReadOnlyList<string>? known,
        CancellationToken cancellationToken)
    {
        var sql = ClaimSql(_table, _origin, node, batchSize, lease, known);

        return await _db.Set<OutboxMessage>()
            .FromSql(sql)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    internal static FormattableString ClaimSql(
        OutboxTableName table,
        OutboxOrigin origin,
        string node,
        int batchSize,
        TimeSpan lease,
        IReadOnlyList<string>? known)
    {
        var originFilter = origin.IsDeployed
            ? "(\"Origin\" = {6} OR \"Origin\" IS NULL)"
            : "\"Origin\" = {6}";
        return FormattableStringFactory.Create(
            $$"""
            UPDATE {{table}} m
               SET "LockedUntil" = now() + ({0} * interval '1 second'),
                   "LockedBy" = {1}
             WHERE m."Id" IN (
                   SELECT "Id" FROM {{table}}
                    WHERE "ProcessedAt" IS NULL AND "DeadAt" IS NULL
                      AND {{originFilter}}
                      AND "NextAttemptAt" <= now()
                      AND ("LockedUntil" IS NULL OR "LockedUntil" < now())
                      AND (NOT {2} OR "Transport" <> {3}
                           OR lower("EventType") = ANY({4}))
                    ORDER BY "OccurredAt"
                    LIMIT {5}
                    FOR UPDATE SKIP LOCKED)
            RETURNING m.*
            """,
            lease.TotalSeconds,
            node,
            known is not null,
            OutboxTransports.InProcess,
            known?.ToArray() ?? [],
            batchSize,
            origin.Value);
    }

    private async Task<List<OutboxMessage>> ClaimWithLinqAsync(
        string node,
        int batchSize,
        DateTimeOffset now,
        DateTimeOffset lockedUntil,
        IReadOnlyList<string>? known,
        CancellationToken cancellationToken)
    {
        var query = _db.Set<OutboxMessage>().OwnedBy(_origin)
            .Where(m => m.ProcessedAt == null
                        && m.DeadAt == null
                        && m.NextAttemptAt <= now
                        && (m.LockedUntil == null || m.LockedUntil < now));
        if (known is not null)
            query = query.Where(m => m.Transport != OutboxTransports.InProcess || known.Contains(m.EventType.ToLower()));

        var candidates = await query
            .OrderBy(m => m.OccurredAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var msg in candidates)
        {
            msg.LockedBy = node;
            msg.LockedUntil = lockedUntil;
        }

        if (candidates.Count > 0)
            await _db.SaveChangesAsync(cancellationToken);

        return candidates;
    }

    private static string Truncate(string value, int max) =>
        string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..max];
}

public sealed record OutboxUnclaimableEventType(string EventType, int Count);
