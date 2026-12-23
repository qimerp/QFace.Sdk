using QimErp.Shared.Common.AppSettings.Authorization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Runtime.CompilerServices;
using System.Transactions;
using QimErp.Shared.Common.Logging;
using QimErp.Shared.Common.Outbox;
using QimErp.Shared.Common.Outbox.Transports;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Services.Workflow;

namespace QimErp.Shared.Common.Interceptors;

public class AuditEntitySaveChangesInterceptor(
    ICurrentUserService userContextService,
    ILogger<AuditEntitySaveChangesInterceptor> logger,
    IServiceProvider serviceProvider,
    IConfiguration? configuration = null,
    IPublisher? publisher = null)
    : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, List<IDomainEvent>> _contextEvents = [];
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        DbContext? context = eventData.Context;
        if (context == null)
        {
            logger.LogWarning("DbContext is null in SavingChangesAsync");
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        try
        {
            logger.LogDebug("Starting pre-save processing for context: {Context}", context.GetType().Name);

            await RunPreSaveAsync(context, cancellationToken);

            logger.LogDebug("Successfully completed pre-save processing for context: {Context}", context.GetType().Name);
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred during pre-save processing for context: {Context}", context.GetType().Name);
            _contextEvents.Remove(context);
            throw;
        }
    }


    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context == null)
        {
            logger.LogWarning("DbContext is null in SavedChangesAsync");
            return await base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        try
        {
            if (BulkSeedScope.IsSuppressed)
            {
                _contextEvents.Remove(context);
                return await base.SavedChangesAsync(eventData, result, cancellationToken);
            }

            // Events are already outbox rows; never Tell, MediatR-publish or start Temporal here.
            if (_contextEvents.TryGetValue(context, out var leftover) && leftover.Count > 0)
            {
                logger.LogWarning(
                    "Discarding {EventCount} in-memory event(s) after SaveChanges — they should have been " +
                    "persisted to OutboxMessages during SavingChanges. Ensure IOutbox is registered via AddDbContextWithOutbox.",
                    leftover.Count);
            }

            _contextEvents.Remove(context);
            return await base.SavedChangesAsync(eventData, result, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred during post-save event processing for context: {Context}", context.GetType().Name);
            _contextEvents.Remove(context);
            throw;
        }
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        var context = eventData.Context;
        if (context == null)
        {
            logger.LogWarning("DbContext is null in SavingChanges");
            return base.SavingChanges(eventData, result);
        }

        try
        {
            logger.LogDebug("Starting pre-save processing for context: {Context} (sync)", context.GetType().Name);

            RunPreSaveAsync(context, CancellationToken.None).GetAwaiter().GetResult();

            logger.LogDebug("Successfully completed pre-save processing for context: {Context} (sync)", context.GetType().Name);
            return base.SavingChanges(eventData, result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred during pre-save processing for context: {Context} (sync)", context.GetType().Name);
            _contextEvents.Remove(context);
            throw;
        }
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        var context = eventData.Context;
        if (context == null)
        {
            logger.LogWarning("DbContext is null in SavedChanges");
            return base.SavedChanges(eventData, result);
        }

        try
        {
            if (BulkSeedScope.IsSuppressed)
            {
                _contextEvents.Remove(context);
                return base.SavedChanges(eventData, result);
            }

            if (_contextEvents.TryGetValue(context, out var leftover) && leftover.Count > 0)
            {
                logger.LogWarning(
                    "Discarding {EventCount} in-memory event(s) after SaveChanges (sync) — expected outbox persistence during SavingChanges.",
                    leftover.Count);
            }

            _contextEvents.Remove(context);
            return base.SavedChanges(eventData, result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred during post-save event processing for context: {Context} (sync)", context.GetType().Name);
            _contextEvents.Remove(context);
            throw;
        }
    }


    private async Task PublishWorkflowEventsWithTransactionAsync(
        List<IDomainEvent> events,
        DbContext context,
        CancellationToken cancellationToken)
    {
        if (publisher == null || events.Count == 0) return;

        logger.LogDebug("Publishing {EventCount} workflow events with transaction", events.Count);

        using var transactionScope = new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions
            {
                IsolationLevel = IsolationLevel.ReadCommitted,
                Timeout = TimeSpan.FromMinutes(5)
            },
            TransactionScopeAsyncFlowOption.Enabled);

        try
        {
            await PublishWorkflowEventsAsync(events, cancellationToken);
            transactionScope.Complete();
            logger.LogDebug("Successfully published {EventCount} workflow events with transaction", events.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish workflow events with transaction, rolling back");
            throw;
        }
    }



    private async Task PublishWorkflowEventsAsync(List<IDomainEvent> events, CancellationToken cancellationToken)
    {
        if (events.Count == 0) return;

        var failedEvents = new List<(IDomainEvent Event, Exception Exception)>();

        foreach (var domainEvent in events)
        {
            try
            {
                if (publisher != null)
                {
                    await publisher.Publish(domainEvent, cancellationToken);
                    logger.LogDebug("Successfully published {EventType} using IPublisher", domainEvent.GetType().Name);
                }
                else
                {
                    logger.LogWarning("No IPublisher registered. Event {EventType} will not be dispatched in-process.",
                        domainEvent.GetType().Name);
                    failedEvents.Add((domainEvent, new InvalidOperationException("No IPublisher registered")));
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to publish workflow event {EventType}", domainEvent.GetType().Name);
                failedEvents.Add((domainEvent, ex));
            }
        }

        if (failedEvents.Count > 0)
        {
            var failedEventTypes = string.Join(", ", failedEvents.Select(f => f.Event.GetType().Name));
            logger.LogError("Failed to publish {FailedCount} out of {TotalCount} events: {EventTypes}",
                failedEvents.Count, events.Count, failedEventTypes);

            if (failedEvents.Any(f => IsCriticalEvent(f.Event)))
            {
                throw new InvalidOperationException($"Critical workflow events failed to publish: {failedEventTypes}");
            }

            await StoreFailedEventsAsync(failedEvents, cancellationToken);
        }
    }

    private bool IsCriticalEvent(IDomainEvent domainEvent)
    {
        return domainEvent is WorkflowStatusChangedEvent or WorkflowApprovalRequiredEvent or WorkflowChangedEvent;
    }

    private Task StoreFailedEventsAsync(
        List<(IDomainEvent Event, Exception Exception)> failedEvents,
        CancellationToken cancellationToken)
    {
        foreach (var (eventItem, exception) in failedEvents)
        {
            logger.LogWarning("Storing failed event {EventType} for later retry. Error: {Error}",
                eventItem.GetType().Name, exception.Message);
        }

        return Task.CompletedTask;
    }

    private async Task RunPreSaveAsync(DbContext context, CancellationToken cancellationToken)
    {
        StampOutboxOrigin(context);
        GuardTenantOwnedRowsAreNotGlobal(context);
        GuardMoneyHasCurrency(context);
        SetTenantIdOnEntities(context);
        SetCompanyIdOnEntities(context);
        GuardCrossCompanyWrites(context);
        GuardModifiedEmployeesRetainHomeCompany(context);

        if (BulkSeedScope.IsSuppressed)
        {
            AddAuditMetadata(context);
            ClearPendingDomainEvents(context);
            logger.LogDebug("BulkSeedScope active — skipped workflow processing and event capture for {Context}",
                context.GetType().Name);
            return;
        }

        var workflowEvents = new List<IDomainEvent>();
        await ProcessWorkflowEntitiesAsync(workflowEvents, cancellationToken, context);
        await CaptureWorkflowEventsAsync(workflowEvents, context, cancellationToken);
        var leftovers = PersistCapturedEventsToOutbox(workflowEvents);
        _contextEvents.AddOrUpdate(context, leftovers);
        AddAuditMetadata(context);
    }

    private void StampOutboxOrigin(DbContext context)
    {
        var origin = serviceProvider.GetService<OutboxOrigin>();
        if (origin is null) return;

        foreach (var entry in context.ChangeTracker.Entries<OutboxMessage>())
        {
            if (entry.State == EntityState.Added && entry.Entity.Origin is null)
                entry.Entity.Origin = origin.Value;
        }
    }

    private List<IDomainEvent> PersistCapturedEventsToOutbox(List<IDomainEvent> events)
    {
        if (events.Count == 0) return [];

        var outbox = serviceProvider.GetService<IOutbox>();
        if (outbox is null)
        {
            logger.LogError(
                "IOutbox is not registered — {EventCount} event(s) cannot be durably handed off. " +
                "Call AddDbContextWithOutbox (or AddTransactionalOutbox) so DATA-09 outbox rows are written.",
                events.Count);
            return events;
        }

        foreach (var domainEvent in events)
        {
            var entityId = TryResolveEntityIdFromEvent(domainEvent);
            outbox.Add(domainEvent, entityId, entityVersion: 0);
        }

        logger.LogDebug(
            "Persisted {EventCount} event(s) to OutboxMessages in the current SaveChanges transaction",
            events.Count);
        return [];
    }

    private static Guid TryResolveEntityIdFromEvent(IDomainEvent domainEvent)
    {
        var type = domainEvent.GetType();
        foreach (var name in new[] { "EntityId", "Id", "AggregateId" })
        {
            var prop = type.GetProperty(name);
            if (prop is null) continue;
            var value = prop.GetValue(domainEvent);
            if (value is Guid g) return g;
            if (value is string s && Guid.TryParse(s, out var parsed)) return parsed;
            if (value is long or int) return OutboxEntityId.FromValue(value);
        }

        return Guid.CreateVersion7();
    }

    private static void GuardMoneyHasCurrency(DbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries<Money>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified
                && string.IsNullOrWhiteSpace(entry.Entity.CurrencyCode))
            {
                throw new InvalidOperationException(
                    $"SaveChanges aborted: a {entry.Metadata.DisplayName()} amount has no currency.");
            }
        }
    }

    private static void GuardTenantOwnedRowsAreNotGlobal(DbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified
                && entry.Entity is ITenantOwnedEntity
                && entry.Entity.IsGlobal)
            {
                throw new InvalidOperationException(
                    $"SaveChanges aborted: {entry.Entity.GetType().Name} is tenant-owned and cannot be saved as a global row.");
            }
        }
    }

    private void SetTenantIdOnEntities(DbContext context)
    {
        var entriesToStamp = context.ChangeTracker.Entries<AuditableEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified
                        && string.IsNullOrWhiteSpace(e.Entity.TenantId)
                        && !e.Entity.IsGlobal)   // global entities are cross-tenant; never stamp a TenantId on them
            .ToList();

        if (entriesToStamp.Count == 0)
        {
            return;
        }

        var tenantId = userContextService?.GetTenantId() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(tenantId))
        {
            var explicitTenantId = context.ChangeTracker
                .Entries<AuditableEntity>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified
                            && !string.IsNullOrWhiteSpace(e.Entity.TenantId))
                .Select(e => e.Entity.TenantId)
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(explicitTenantId))
            {
                tenantId = explicitTenantId;
                logger.LogDebug(
                    "TenantId resolved from explicitly-stamped sibling entity in batch: {TenantId}",
                    tenantId);
            }
            else
            {
                var nonAuditableTenantId = context.ChangeTracker
                    .Entries()
                    .Where(e => e.State is EntityState.Added or EntityState.Modified
                                && e.Entity is not AuditableEntity)
                    .Select(e => e.Metadata.FindProperty("TenantId") is not null
                        ? e.Property("TenantId").CurrentValue?.ToString()
                        : e.Entity.GetType().GetProperty("TenantId")?.GetValue(e.Entity)?.ToString())
                    .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

                if (!string.IsNullOrWhiteSpace(nonAuditableTenantId))
                {
                    tenantId = nonAuditableTenantId;
                    logger.LogDebug(
                        "TenantId resolved from non-AuditableEntity in batch (e.g. IdentityUser): {TenantId}",
                        tenantId);
                }
                else
                {
                    throw new InvalidOperationException(
                        "SaveChanges aborted: TenantId is missing from both the ambient ICurrentUserService context " +
                        "and all entities in the batch. " +
                        "In non-HTTP contexts (Temporal activities, background jobs), call " +
                        "ICurrentUserService.SetContext(tenantId, ...) before any SaveChanges, " +
                        "or start the workflow with a tenant header so TenantHeaderWorkerInterceptor seeds the activity.");
                }
            }
        }

        foreach (var entry in entriesToStamp)
        {
            entry.Entity.TenantId = tenantId;
            if (IsAnonymous(entry.Entity))
                logger.LogDebug("Set TenantId={TenantId} on {EntityType}", tenantId, entry.Entity.GetType().Name);
            else
                logger.LogDebug("Set TenantId={TenantId} on {EntityType} {EntityId}",
                    tenantId, entry.Entity.GetType().Name,
                    entry.Entity.GetType().GetProperty("Id")?.GetValue(entry.Entity));
        }
    }

    private void SetCompanyIdOnEntities(DbContext context)
    {
        var scope = CompanyContext.CurrentScope;
        foreach (var entry in context.ChangeTracker.Entries<AppSetting>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (AppSettingMetadataScopeExecutor.CurrentTenantId.Length == 0) continue;
            var row = entry.Entity;
            if (!AppSettingMetadataScopeExecutor.CanWrite(row.TenantId, row.CompanyId, row.Key, row.Category, row.Scope, row.IsGlobal))
                throw new AppSettingScopeViolationException("The settings metadata operation cannot write this row.");
            var scopeUpgrade = entry.State == EntityState.Modified && row.CompanyId.Length == 0
                && (row.Key is "microsoft365.graph_config" or "microsoft365.sign_in_binding")
                && row.Scope == AppSettingScope.TenantOnly
                && entry.Property(x => x.Scope).OriginalValue == AppSettingScope.CompanyOverridable;
            if (entry.State is EntityState.Modified or EntityState.Deleted
                && (!AppSettingMetadataScopeExecutor.CanWrite(entry.Property(x => x.TenantId).OriginalValue,
                    entry.Property(x => x.CompanyId).OriginalValue, entry.Property(x => x.Key).OriginalValue,
                    entry.Property(x => x.Category).OriginalValue, scopeUpgrade ? AppSettingScope.TenantOnly : entry.Property(x => x.Scope).OriginalValue,
                    entry.Property(x => x.IsGlobal).OriginalValue)
                    || row.TenantId != entry.Property(x => x.TenantId).OriginalValue
                    || row.CompanyId != entry.Property(x => x.CompanyId).OriginalValue
                    || row.Key != entry.Property(x => x.Key).OriginalValue
                    || row.Category != entry.Property(x => x.Category).OriginalValue
                    || (!scopeUpgrade && row.Scope != entry.Property(x => x.Scope).OriginalValue)))
                throw new AppSettingScopeViolationException("Settings metadata ownership cannot change.");
        }
        foreach (var entry in context.ChangeTracker.Entries<AppSetting>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                                 && (e.Entity.Scope == AppSettingScope.TenantOnly
                                     || e.Property(x => x.Scope).OriginalValue == AppSettingScope.TenantOnly)))
        {
            if (!scope.IsTenantWideWriter && !AppSettingMetadataScopeExecutor.CanWrite(entry.Entity.TenantId,
                    entry.Entity.CompanyId, entry.Entity.Key, entry.Entity.Category, entry.Entity.Scope, entry.Entity.IsGlobal))
                throw new AppSettingScopeViolationException("Tenant-only settings require tenant-wide write access.");

            if (entry.Entity.IsGlobal || string.IsNullOrWhiteSpace(entry.Entity.TenantId)
                                      || !string.IsNullOrEmpty(entry.Entity.CompanyId))
                throw new AppSettingScopeViolationException("Tenant-only settings must belong to a tenant and have no company owner.");
        }

        // "" is tenant-shared, not unset — an edit must never convert a shared row to company-owned.
        var entriesToStamp = context.ChangeTracker.Entries<AuditableEntity>()
            .Where(e => e.State is EntityState.Added
                        && string.IsNullOrWhiteSpace(e.Entity.CompanyId)
                        && !e.Entity.IsGlobal
                        && e.Entity is not ITenantWideEntity
                        && e.Entity is not AppSetting { Scope: AppSettingScope.TenantOnly }
                        && !(e.Entity is AppSetting setting && AppSettingMetadataScopeExecutor.CanWrite(setting.TenantId,
                            setting.CompanyId, setting.Key, setting.Category, setting.Scope, setting.IsGlobal)))
            .ToList();

        if (entriesToStamp.Count == 0)
        {
            return;
        }

        if (CompanyStampScope.TryGetPriorityOverride(out var priorityCompanyId))
        {
            if (priorityCompanyId.Length == 0)
            {
                GuardEmployeesHaveHomeCompany(entriesToStamp);
            }
            else if (scope.FilterActive
                     && !scope.AllowedCompanyIds.Contains(priorityCompanyId, StringComparer.Ordinal))
            {
                var priorityTypeNames = entriesToStamp
                    .Select(e => e.Entity.GetType().Name)
                    .Distinct(StringComparer.Ordinal)
                    .Take(5);

                throw new CrossCompanyWriteException(
                    $"SaveChanges aborted: {string.Join(", ", priorityTypeNames)} would be written to a company " +
                    "outside the current company scope.");
            }

            StampCompanyId(entriesToStamp, priorityCompanyId);
            return;
        }

        // Flag off must never throw: every row is tenant-shared, exactly as before multi-company.
        if (!scope.MultiCompanyEnabled)
        {
            StampCompanyId(entriesToStamp, string.Empty);
            return;
        }

        string? companyId = scope.EffectiveCompanyId;

        if (string.IsNullOrEmpty(companyId))
        {
            companyId = context.ChangeTracker
                .Entries<AuditableEntity>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified
                            && !string.IsNullOrWhiteSpace(e.Entity.CompanyId))
                .Select(e => e.Entity.CompanyId)
                .FirstOrDefault();

            if (!string.IsNullOrEmpty(companyId))
            {
                logger.LogDebug(
                    "CompanyId resolved from explicitly-stamped sibling entity in batch: {CompanyId}",
                    companyId);
            }
        }

        if (string.IsNullOrEmpty(companyId) && CompanyStampScope.TryGetOverride(out var overrideCompanyId))
        {
            if (string.IsNullOrEmpty(overrideCompanyId))
            {
                GuardEmployeesHaveHomeCompany(entriesToStamp);
            }

            StampCompanyId(entriesToStamp, overrideCompanyId);
            return;
        }

        if (string.IsNullOrEmpty(companyId))
        {
            if (BulkSeedScope.IsSuppressed)
            {
                GuardEmployeesHaveHomeCompany(entriesToStamp);

                logger.LogWarning(
                    "BulkSeedScope active with no company write target — stamping {EntityCount} row(s) as tenant-shared. " +
                    "Wrap the seeder in CompanyStampScope.Enter(companyId) or CompanyStampScope.EnterShared() to make this explicit.",
                    entriesToStamp.Count);
                StampCompanyId(entriesToStamp, string.Empty);
                return;
            }

            GuardEmployeesHaveHomeCompany(entriesToStamp);

            var entityTypeNames = entriesToStamp
                .Select(e => e.Entity.GetType().Name)
                .Distinct(StringComparer.Ordinal)
                .Take(5)
                .ToList();

            throw new InvalidOperationException(
                $"SaveChanges aborted: no company write target for {string.Join(", ", entityTypeNames)}. " +
                $"{scope.RealCompanyIds.Count()} company/companies are in scope and none was selected as active. " +
                "Fix by one of: send the X-Company-Id header on the request; " +
                "call entity.WithCompanyId(id) before saving; " +
                "call entity.AsTenantShared() if the record really is tenant-wide; " +
                "or in Temporal/background code put a CompanyId property on the activity request " +
                "or wrap the save in CompanyStampScope.Enter(companyId).");
        }

        StampCompanyId(entriesToStamp, companyId);
    }

    private void StampCompanyId(List<EntityEntry<AuditableEntity>> entries, string companyId)
    {
        foreach (var entry in entries)
        {
            entry.Entity.CompanyId = companyId;
            logger.LogDebug("Set CompanyId={CompanyId} on {EntityType}", companyId, entry.Entity.GetType().Name);
        }
    }

    private static void GuardEmployeesHaveHomeCompany(List<EntityEntry<AuditableEntity>> entries)
    {
        var employeeTypes = entries
            .Where(e => e.Entity is EmployeeBase)
            .Select(e => e.Entity.GetType().Name)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (employeeTypes.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            $"SaveChanges aborted: {string.Join(", ", employeeTypes)} would be saved with no home company. " +
            "An employee always belongs to exactly one company: call employee.WithCompanyId(id), or wrap the save " +
            "in CompanyStampScope.Enter(companyId). Tenant-wide HR staff are expressed by calling " +
            "employee.WithVisibilityAcrossCompanies(true) on top of a home company — never by leaving the company empty.");
    }

    /// <summary>Deliberately ignores <c>scope.FilterActive</c> and <c>BulkSeedScope.IsSuppressed</c>: those are the windows <see cref="GuardCrossCompanyWrites"/> misses.</summary>
    private static void GuardModifiedEmployeesRetainHomeCompany(DbContext context)
    {
        var scope = CompanyContext.CurrentScope;

        if (!scope.MultiCompanyEnabled)
        {
            return;
        }

        var blankedEmployees = context.ChangeTracker.Entries<AuditableEntity>()
            .Where(e => e.State == EntityState.Modified && e.Entity is EmployeeBase)
            .Where(e =>
            {
                var property = e.Property(nameof(AuditableEntity.CompanyId));
                var originalCompanyId = property.OriginalValue as string ?? string.Empty;
                var currentCompanyId = property.CurrentValue as string ?? string.Empty;
                return !string.IsNullOrWhiteSpace(originalCompanyId) && string.IsNullOrWhiteSpace(currentCompanyId);
            })
            .ToList();

        GuardEmployeesHaveHomeCompany(blankedEmployees);
    }

    private static bool IsAuthorizedSessionRevocation(DbContext context, Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<AuditableEntity> entry)
    {
        if (entry.Entity is not IIdentitySessionRevocationTarget session
            || context is not IIdentitySessionRevocationWriteContext proof
            || !AppSettingMetadataScopeExecutor.CanAuthorizeSessionRevocation(proof.RevocationTenantId, proof.RevocationTargetCompanyId))
            return false;
        if (entry.State != EntityState.Modified || proof.RevocationActorId != AppSettingMetadataScopeExecutor.CurrentActorId
            || entry.Entity.TenantId != proof.RevocationTenantId || entry.Entity.IsGlobal
            || session.IsActive || entry.Property(nameof(IIdentitySessionRevocationTarget.IsActive)).OriginalValue is not true
            || entry.Properties.Where(p => p.IsModified).Any(p => p.Metadata.Name != nameof(IIdentitySessionRevocationTarget.IsActive)))
            throw new CrossCompanyWriteException("The identity session revocation does not match its authorized operation.");
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null || key.Properties.Count != 1 || key.Properties[0].ClrType != typeof(Guid))
            throw new CrossCompanyWriteException("The identity session revocation target is invalid.");
        var id = entry.Property(key.Properties[0].Name);
        if (id.CurrentValue is not Guid sessionId || !Equals(id.CurrentValue, id.OriginalValue)
            || !proof.RevocationSessionIds.Contains(sessionId.ToString(), StringComparer.Ordinal))
            throw new CrossCompanyWriteException("The identity session is outside the authorized revocation set.");
        foreach (var name in new[] { nameof(AuditableEntity.TenantId), nameof(AuditableEntity.CompanyId),
                     nameof(AuditableEntity.IsGlobal), nameof(IIdentitySessionRevocationTarget.UserId) })
        {
            var property = entry.Property(name);
            if (!Equals(property.CurrentValue, property.OriginalValue))
                throw new CrossCompanyWriteException("Identity session ownership cannot change during revocation.");
        }
        return true;
    }

    /// <summary>Degrades to a CurrentValue check for rows attached via IgnoreQueryFilters + AsNoTracking + Update(); tenant-shared rows stay writable tenant-wide.</summary>
    private void GuardCrossCompanyWrites(DbContext context)
    {
        var scope = CompanyContext.CurrentScope;

        if (!scope.FilterActive || BulkSeedScope.IsSuppressed)
        {
            return;
        }

        var ownersWithModifiedOwned = CollectOwnersWithModifiedOwnedEntries(context);
        var entries = context.ChangeTracker.Entries<AuditableEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                || (e.State == EntityState.Unchanged && ownersWithModifiedOwned.Contains(e.Entity)))
            .ToList();

        foreach (var entry in entries)
        {
            if (entry.Metadata.FindProperty(nameof(AuditableEntity.CompanyId)) is null)
                continue;

            if (IsAuthorizedSessionRevocation(context, entry)) continue;

            if (entry.Entity is AppSetting metadataSetting && AppSettingMetadataScopeExecutor.CanWrite(
                    metadataSetting.TenantId, metadataSetting.CompanyId, metadataSetting.Key,
                    metadataSetting.Category, metadataSetting.Scope, metadataSetting.IsGlobal))
                continue;

            var entityTypeName = entry.Entity.GetType().Name;

            // Check OriginalValue: flipping EnableGlobal() on a Modified row would otherwise bypass the guard.
            var wasGlobal = WasGlobal(entry);

            if (entry.State == EntityState.Modified && !wasGlobal && entry.Entity.IsGlobal)
            {
                throw new CrossCompanyWriteException(
                    $"SaveChanges aborted: {entityTypeName} would be promoted to a global row, making it readable " +
                    "by every tenant. Promoting an existing tenant row to global is not an ordinary write.");
            }

            if (wasGlobal)
                continue;

            var property = entry.Property(nameof(AuditableEntity.CompanyId));

            // Check OriginalValue: IgnoreQueryFilters() + re-stamping CompanyId would otherwise bypass the guard.
            var originalCompanyId = entry.State == EntityState.Added
                ? string.Empty
                : property.OriginalValue as string ?? string.Empty;
            var currentCompanyId = property.CurrentValue as string ?? string.Empty;

            if (entry.State is EntityState.Added or EntityState.Modified
                && currentCompanyId.Length > 0
                && !scope.AllowedCompanyIds.Contains(currentCompanyId, StringComparer.Ordinal))
            {
                throw new CrossCompanyWriteException(
                    $"SaveChanges aborted: {entityTypeName} would be written to a company outside the current company scope. " +
                    $"State: {entry.State}.");
            }

            if (originalCompanyId.Length > 0
                && !scope.AllowedCompanyIds.Contains(originalCompanyId, StringComparer.Ordinal))
            {
                throw new CrossCompanyWriteException(
                    $"SaveChanges aborted: {entityTypeName} belongs to a company outside the current company scope. " +
                    $"State: {entry.State}.");
            }

            if (entry.State == EntityState.Modified
                && originalCompanyId.Length > 0
                && currentCompanyId.Length == 0)
            {
                throw new CrossCompanyWriteException(
                    $"SaveChanges aborted: {entityTypeName} would be widened from company-owned to tenant-shared, " +
                    "making it readable by every company in the tenant. Create tenant-shared rows deliberately with " +
                    "AsTenantShared() or CompanyStampScope.EnterShared() instead of widening an existing row.");
            }

            if (originalCompanyId.Length > 0
                && !string.Equals(originalCompanyId, currentCompanyId, StringComparison.Ordinal))
            {
                if (serviceProvider.GetService<AnonymousRequestContext>()?.IsAnonymous == true)
                    logger.LogWarning(
                        "Cross-company move: {EntityType} moved from company {FromCompanyId} to {ToCompanyId}",
                        entityTypeName, originalCompanyId, currentCompanyId);
                else
                    logger.LogWarning(
                        "Cross-company move: {EntityType} moved from company {FromCompanyId} to {ToCompanyId} by user {UserId}",
                        entityTypeName, originalCompanyId, currentCompanyId, userContextService?.GetUserId());
            }
        }
    }

    private static bool WasGlobal(EntityEntry<AuditableEntity> entry)
    {
        if (entry.State == EntityState.Added
            || entry.Metadata.FindProperty(nameof(AuditableEntity.IsGlobal)) is null)
        {
            return entry.Entity.IsGlobal;
        }

        return entry.Property(nameof(AuditableEntity.IsGlobal)).OriginalValue is true;
    }

    private void AddAuditMetadata(DbContext context)
    {
        var ownersWithModifiedOwned = CollectOwnersWithModifiedOwnedEntries(context);
        var entries = context.ChangeTracker.Entries<AuditableEntity>();

        foreach (var entry in entries)
        {
            var anonymous = IsAnonymous(entry.Entity);
            var userId = anonymous ? IAnonymousRecord.Actor : userContextService.GetUserId();
            var tenantId = userContextService.GetTenantId();
            var email = anonymous ? string.Empty : userContextService.GetUserEmail();
            var name = anonymous ? string.Empty : userContextService.GetUserName();
            var timestamp = DateTime.UtcNow;

            try
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        logger.LogDebug("Processing added entity: {EntityType}, Id: {EntityId}",
                            entry.Entity.GetType().Name, entry.Entity.TenantId);
                        entry.Entity
                            .OnCreate(userId, email, name)
                            .AddAuditMetadata(userId, email, name, timestamp);

                        if (string.IsNullOrWhiteSpace(entry.Entity.TenantId) && !entry.Entity.IsGlobal)
                        {
                            entry.Entity.TenantId = tenantId;
                        }

                        logger.LogDebug("Added metadata to entity: {EntityType}, TenantId: {EntityId}",
                            entry.Entity.GetType().Name, entry.Entity.TenantId);
                        break;

                    case EntityState.Modified:
                    case EntityState.Unchanged when ownersWithModifiedOwned.Contains(entry.Entity):
                        logger.LogDebug("Processing modified entity: {EntityType}, TenantId: {EntityId}",
                            entry.Entity.GetType().Name, entry.Entity.TenantId);
                        entry.Entity
                            .AddAuditMetadata(userId, email, name, timestamp);

                        // Mutating only an owned value object (e.g. Money) leaves the owning AuditableEntity Unchanged;
                        // mark audit fields and Version modified so the UPDATE stamps LastModified and enforces optimistic concurrency.
                        if (entry.State == EntityState.Unchanged)
                        {
                            MarkModifiedAuditProperties(entry);
                        }

                        TryIncrementOptimisticVersion(entry);

                        if (entry.Entity.DataStatus != entry.Entity.PreviousDataStatus)
                        {
                            entry.Entity.OnDataStatusChange(entry.Entity.DataStatus ?? DataState.Active);
                        }

                        logger.LogDebug("Modified metadata for entity: {EntityType}, TenantId: {EntityId}",
                            entry.Entity.GetType().Name, entry.Entity.TenantId);
                        break;

                    case EntityState.Detached:
                    case EntityState.Unchanged:
                    case EntityState.Deleted:
                    default:
                        logger.LogDebug(
                            "Skipping entity state: {EntityState}, EntityType: {EntityType}, TenantId: {EntityId}",
                            entry.State, entry.Entity.GetType().Name, entry.Entity.TenantId);
                        break;
                }

                if (anonymous && entry.State is EntityState.Added or EntityState.Modified)
                    RemoveActorAndExactTimes(entry);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error occurred while processing entity: {EntityType}, TenantId: {EntityId}",
                    entry.Entity.GetType().Name, entry.Entity.TenantId);
                throw;
            }
        }
    }

    private static readonly string[] AnonymousActorIdProperties =
    [
        nameof(AuditableEntity.CreatedByUserId),
        nameof(AuditableEntity.LastModifiedByUserId),
        nameof(AuditableEntity.EntityStatusCreatedByUserId),
        nameof(AuditableEntity.EntityStatusLastModifiedByUserId)
    ];

    private static readonly string[] AnonymousActorDetailProperties =
    [
        nameof(AuditableEntity.CreatedByEmail),
        nameof(AuditableEntity.CreatedByName),
        nameof(AuditableEntity.LastModifiedByEmail),
        nameof(AuditableEntity.LastModifiedByName),
        nameof(AuditableEntity.EntityStatusCreatedByEmail),
        nameof(AuditableEntity.EntityStatusCreatedByName),
        nameof(AuditableEntity.EntityStatusLastModifiedByEmail),
        nameof(AuditableEntity.EntityStatusLastModifiedByName)
    ];

    private static readonly string[] AnonymousTimestampProperties =
    [
        nameof(AuditableEntity.Created),
        nameof(AuditableEntity.LastModified),
        nameof(AuditableEntity.EntityStatusCreated),
        nameof(AuditableEntity.EntityStatusLastModified)
    ];

    private static bool IsAnonymous(object entity) => entity is IAnonymousRecord { IsAnonymousRecord: true };

    private static void RemoveActorAndExactTimes(EntityEntry<AuditableEntity> entry)
    {
        foreach (var name in AnonymousActorIdProperties)
            SetIfMapped(entry, name, IAnonymousRecord.Actor);

        foreach (var name in AnonymousActorDetailProperties)
            SetIfMapped(entry, name, string.Empty);

        foreach (var name in AnonymousTimestampProperties)
        {
            if (entry.Metadata.FindProperty(name) is null)
                continue;

            var property = entry.Property(name);
            if (property.CurrentValue is DateTime timestamp)
            {
                var utc = timestamp.Kind == DateTimeKind.Local ? timestamp.ToUniversalTime() : timestamp;
                property.CurrentValue = DateTime.SpecifyKind(utc.Date, DateTimeKind.Utc);
            }
        }
    }

    private static void SetIfMapped(EntityEntry<AuditableEntity> entry, string name, string value)
    {
        if (entry.Metadata.FindProperty(name) is not null)
            entry.Property(name).CurrentValue = value;
    }

    private static readonly string[] ModifiedAuditProperties =
    [
        nameof(AuditableEntity.LastModified),
        nameof(AuditableEntity.LastModifiedByUserId),
        nameof(AuditableEntity.LastModifiedByEmail),
        nameof(AuditableEntity.LastModifiedByName),
        nameof(AuditableEntity.EntityStatusLastModifiedByUserId),
        nameof(AuditableEntity.EntityStatusLastModifiedByEmail),
        nameof(AuditableEntity.EntityStatusLastModifiedByName)
    ];

    internal static void MarkModifiedAuditProperties(EntityEntry<AuditableEntity> entry)
    {
        foreach (var name in ModifiedAuditProperties)
        {
            if (entry.Metadata.FindProperty(name) is not null)
                entry.Property(name).IsModified = true;
        }
    }

    internal static HashSet<object> CollectOwnersWithModifiedOwnedEntries(DbContext context)
    {
        var owners = new HashSet<object>(ReferenceEqualityComparer.Instance);
        List<EntityEntry>? deletedOwnedEntries = null;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditableEntity && entry.State == EntityState.Unchanged && HasModifiedOwnedEntries(entry))
            {
                owners.Add(entry.Entity);
            }
            else if (entry.Metadata.IsOwned() && entry.State == EntityState.Deleted)
            {
                (deletedOwnedEntries ??= []).Add(entry);
            }
        }

        if (deletedOwnedEntries is not null)
        {
            // Deleted owned entries (nulled optional OwnsOne or removed OwnsMany items) are detached
            // from their parent navigation, so walk FindOwnership() via key values to locate the owning AuditableEntity.
            var trackedByType = new Dictionary<IEntityType, List<EntityEntry>>();
            foreach (var tracked in context.ChangeTracker.Entries())
            {
                if (tracked.State == EntityState.Detached)
                    continue;

                for (var et = tracked.Metadata; et is not null; et = et.BaseType)
                {
                    if (!trackedByType.TryGetValue(et, out var list))
                        trackedByType[et] = list = [];
                    list.Add(tracked);
                }
            }

            foreach (var deletedOwned in deletedOwnedEntries)
            {
                var rootOwner = FindOwningAuditableEntity(deletedOwned, trackedByType);
                if (rootOwner is not null)
                    owners.Add(rootOwner);
            }
        }

        return owners;
    }

    private static AuditableEntity? FindOwningAuditableEntity(
        EntityEntry ownedEntry,
        Dictionary<IEntityType, List<EntityEntry>> trackedByType)
    {
        var current = ownedEntry;
        while (current.Metadata.IsOwned())
        {
            var ownership = current.Metadata.FindOwnership();
            if (ownership is null || !trackedByType.TryGetValue(ownership.PrincipalEntityType, out var candidates))
                return null;

            var fkProps = ownership.Properties;
            var pkProps = ownership.PrincipalKey.Properties;

            EntityEntry? parent = null;
            foreach (var candidate in candidates)
            {
                var matched = true;
                for (var i = 0; i < fkProps.Count; i++)
                {
                    var fkVal = current.Property(fkProps[i].Name).OriginalValue ?? current.Property(fkProps[i].Name).CurrentValue;
                    var pkVal = candidate.Property(pkProps[i].Name).OriginalValue ?? candidate.Property(pkProps[i].Name).CurrentValue;
                    if (!Equals(fkVal, pkVal))
                    {
                        matched = false;
                        break;
                    }
                }

                if (matched)
                {
                    parent = candidate;
                    break;
                }
            }

            if (parent is null)
                return null;

            if (parent.Entity is AuditableEntity auditable)
                return auditable;

            current = parent;
        }

        return null;
    }

    internal static bool HasModifiedOwnedEntries(EntityEntry entry)
    {
        foreach (var reference in entry.References)
        {
            if (!reference.Metadata.TargetEntityType.IsOwned())
                continue;

            if (reference.IsModified)
                return true;

            var target = reference.TargetEntry;
            if (target is null)
                continue;

            if (target.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                || HasModifiedOwnedEntries(target))
            {
                return true;
            }
        }

        foreach (var collection in entry.Collections)
        {
            if (!collection.Metadata.TargetEntityType.IsOwned())
                continue;

            if (collection.IsModified)
                return true;

            if (collection.CurrentValue is null)
                continue;

            foreach (var item in collection.CurrentValue)
            {
                if (item is null)
                    continue;

                var itemEntry = entry.Context.Entry(item);
                if (itemEntry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                    || HasModifiedOwnedEntries(itemEntry))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void TryIncrementOptimisticVersion(EntityEntry<AuditableEntity> entry)
    {
        var versionProperty = entry.Property(nameof(AuditableEntity.Version));
        if (versionProperty.Metadata.ClrType != typeof(long)
            || versionProperty.Metadata.ValueGenerated == ValueGenerated.OnAddOrUpdate)
        {
            return;
        }

        var originalVersion = versionProperty.OriginalValue is long original
            ? original
            : 1L;
        versionProperty.CurrentValue = originalVersion + 1;
        versionProperty.IsModified = true;
    }

    private async Task CaptureWorkflowEventsAsync(List<IDomainEvent> events, DbContext? context, CancellationToken cancellationToken)
    {
        if (context == null) return;

        var currentUser = userContextService?.GetUserId();
        if (string.IsNullOrWhiteSpace(currentUser))
            currentUser = "system";
        var tenantId = userContextService?.GetTenantId() ?? string.Empty;

        List<EntityEntry<IWorkflowEnabled>> statusChanges = context.ChangeTracker.Entries<IWorkflowEnabled>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified && e.Entity.IsWorkflowEnabled && !IsAnonymous(e.Entity))
            .ToList();

        foreach (EntityEntry<IWorkflowEnabled> entry in statusChanges)
        {
            IWorkflowEnabled entity = entry.Entity;

            WorkflowStatus oldStatus;
            var originalValue = entry.Property(nameof(IWorkflowEnabled.WorkflowStatus)).OriginalValue;

            if (entry.State == EntityState.Added)
            {
                oldStatus = WorkflowStatus.NotStarted;
                logger.LogDebug("Entity {EntityType} {EntityId} is Added. Assuming oldStatus=NotStarted (default for new entities)",
                    entity.EntityType, GetEntityId(entity));
            }
            else if (originalValue == null)
            {
                oldStatus = WorkflowStatus.NotStarted;
                logger.LogWarning("OriginalValue is null for {EntityType} {EntityId} in state {EntityState}. Assuming oldStatus=NotStarted",
                    entity.EntityType, GetEntityId(entity), entry.State);
            }
            else
            {
                oldStatus = (WorkflowStatus)originalValue;
            }

            WorkflowStatus newStatus = entity.WorkflowStatus;

            logger.LogDebug("Checking status change for {EntityType} {EntityId}. EntityState={EntityState}, OldStatus={OldStatus}, NewStatus={NewStatus}",
                entity.EntityType, GetEntityId(entity), entry.State, oldStatus, newStatus);

            WorkflowStatusChangedEvent statusChangeEvent = new()
            {
                EntityType = entity.EntityType,
                EntityId = GetEntityId(entity),
                OldStatus = oldStatus,
                NewStatus = newStatus,
                Comments = entity.WorkflowComments,
                ChangedBy = currentUser,
                Module = GetModuleFor(entity),
                EntityData = GetEntityData(entry),
                TenantId = ResolveTenantIdForEntity(entity)
            };

            events.Add(statusChangeEvent);

            if (newStatus == WorkflowStatus.InProgress && oldStatus != WorkflowStatus.InProgress)
            {
                logger.LogInformation("Status change detected: {EntityType} {EntityId} changed from {OldStatus} to InProgress. Will publish workflow event.",
                    entity.EntityType, GetEntityId(entity), oldStatus);

                var resolvedTenantId = tenantId;
                var tenantIdSource = "userContextService";

                if (string.IsNullOrWhiteSpace(resolvedTenantId))
                {
                    if (entity is AuditableEntity auditableEntity && !string.IsNullOrWhiteSpace(auditableEntity.TenantId))
                    {
                        resolvedTenantId = auditableEntity.TenantId;
                        tenantIdSource = "entity";
                        logger.LogDebug("TenantId from userContextService is empty. Using TenantId from entity: {TenantId}",
                            resolvedTenantId);
                    }
                    else
                    {
                        logger.LogWarning("TenantId is empty from both userContextService and entity for {EntityType} {EntityId}",
                            entity.EntityType, GetEntityId(entity));
                    }
                }

                if (string.IsNullOrWhiteSpace(resolvedTenantId))
                {
                    logger.LogError("Cannot create WorkflowEventMessage - TenantId is empty for {EntityType} {EntityId}. Workflow event will not be published.",
                        entity.EntityType, GetEntityId(entity));
                    continue;
                }

                logger.LogDebug("Using TenantId={TenantId} (source: {TenantIdSource}) for {EntityType} {EntityId}",
                    resolvedTenantId, tenantIdSource, entity.EntityType, GetEntityId(entity));

                var workflowCode = GetWorkflowCodeFromEntity(entity);
                PublishedWorkflowDefinition? publishedDefinition = null;
                var definitionProvider = serviceProvider.GetService<IWorkflowDefinitionProvider>();

                if (definitionProvider != null)
                {
                    var handOffLookup = !string.IsNullOrWhiteSpace(workflowCode)
                        ? await definitionProvider.LookupPublishedDefinitionAsync(
                            resolvedTenantId, workflowCode, entity.EntityType, cancellationToken)
                        : await definitionProvider.LookupPublishedDefinitionByEntityTypeAsync(
                            resolvedTenantId, entity.EntityType, cancellationToken);

                    var handOffGate = serviceProvider.GetService<IWorkflowModuleApprovalGate>();
                    if (handOffLookup.Status == WorkflowDefinitionLookupStatus.Unknown
                        && (handOffGate is null
                            || await handOffGate.IsApprovalModuleEnabledAsync(resolvedTenantId, cancellationToken)))
                    {
                        var handOffOperation = entry.State == EntityState.Added ? "CREATE" : "UPDATE";
                        WorkflowApprovalGateMetrics.RecordStateUnreadable(
                            WorkflowApprovalGateMetrics.DefinitionSource, GetModuleFor(entity), entity.EntityType, handOffOperation);
                        throw new WorkflowApprovalStateUnavailableException(
                            resolvedTenantId, GetModuleFor(entity), entity.EntityType, handOffOperation);
                    }

                    publishedDefinition = handOffLookup.Definition;

                    if (publishedDefinition != null && string.IsNullOrWhiteSpace(workflowCode))
                    {
                        workflowCode = publishedDefinition.WorkflowCode;
                        SetWorkflowCodeOnEntity(entity, workflowCode);
                        logger.LogDebug("Auto-detected WorkflowCode={WorkflowCode} from central provider for EntityType={EntityType}",
                            workflowCode, entity.EntityType);
                    }
                }

                string? currentState = null;
                string? nextStepCode = null;
                if (publishedDefinition?.Definition?.Steps != null &&
                    publishedDefinition.Definition.Steps.Any())
                {
                    var stepsOrdered = publishedDefinition.Definition.Steps.OrderBy(s => s.Order).ToList();
                    if (stepsOrdered.Count > 0)
                    {
                        currentState = stepsOrdered[0].StepCode;
                        logger.LogDebug("Determined CurrentState={CurrentState} from first step for {EntityType}",
                            currentState, entity.EntityType);
                    }
                    if (stepsOrdered.Count > 1)
                    {
                        nextStepCode = stepsOrdered[1].StepCode;
                        logger.LogDebug("Determined NextStepCode={NextStepCode} from second step for {EntityType}",
                            nextStepCode, entity.EntityType);
                    }
                }

                var workflowHistoryId = entity.CurrentWorkflowHistoryId?.ToString() ?? "";

                if (string.IsNullOrWhiteSpace(workflowHistoryId))
                {
                    var generatedWorkflowHistoryId = Guid.CreateVersion7();
                    entity.CurrentWorkflowHistoryId = generatedWorkflowHistoryId;
                    workflowHistoryId = generatedWorkflowHistoryId.ToString();

                    logger.LogWarning(
                        "CurrentWorkflowHistoryId was not set for {EntityType} {EntityId}; generated {WorkflowHistoryId}. WorkflowCode={WorkflowCode}",
                        entity.EntityType, GetEntityId(entity), workflowHistoryId, workflowCode);
                }
                else
                {
                    logger.LogDebug("CurrentWorkflowHistoryId={WorkflowHistoryId} is set for {EntityType} {EntityId}",
                        workflowHistoryId, entity.EntityType, GetEntityId(entity));
                }

                var subjectContext = WorkflowSubjectContext.FromEntity(entity);
                var excludedApproverIds = ResolveExcludedApproverEmployeeIds(entity);

                var workflowMessage = new WorkflowEventMessage
                {
                    EntityType = entity.EntityType,
                    EntityId = GetEntityId(entity),
                    EntityName = GetEntityDisplayName(entity),
                    WorkflowCode = workflowCode ?? string.Empty,
                    WorkflowId = workflowHistoryId,
                    RequiredApprovalLevel = null,
                    InitiatedBy = userContextService?.GetUserEmail() ?? currentUser,
                    Module = GetModuleFor(entity),
                    EntityData = GetEntityData(entry),
                    TenantId = resolvedTenantId,
                    CompanyId = await ResolveWorkflowCompanyAsync(context, entity, resolvedTenantId, cancellationToken),
                    TriggeredBy = currentUser,
                    UserName = userContextService?.GetUserName(),
                    CurrentState = currentState,
                    NextStepCode = nextStepCode,
                    SubjectContextType = subjectContext.ContextType,
                    SubjectContextId = subjectContext.ContextId,
                    ExcludedApproverEmployeeIds = excludedApproverIds
                };

                logger.LogDebug("Created WorkflowEventMessage for {EntityType} {EntityId}. WorkflowId={WorkflowId}, WorkflowCode={WorkflowCode}, TenantId={TenantId} (source: {TenantIdSource})",
                    entity.EntityType, GetEntityId(entity), workflowHistoryId, workflowCode, resolvedTenantId, tenantIdSource);

                var approvalGate = serviceProvider.GetService<IWorkflowModuleApprovalGate>();
                if (approvalGate is not null
                    && !await approvalGate.IsApprovalModuleEnabledAsync(resolvedTenantId, cancellationToken))
                {
                    logger.LogDebug(
                        "Workflow module not installed for tenant {TenantId} — skipping outbox Temporal hand-off for {EntityType} {EntityId}",
                        resolvedTenantId, entity.EntityType, GetEntityId(entity));
                    continue;
                }

                // Enqueue WorkflowApprovalRequired in the same transaction — never start Temporal here.
                var approvalOutbox = serviceProvider.GetService<IOutbox>();
                if (approvalOutbox is null)
                {
                    logger.LogError(
                        "IOutbox is not registered. Cannot durably enqueue WorkflowApprovalRequired for {EntityType} {EntityId}.",
                        entity.EntityType, GetEntityId(entity));
                }
                else
                {
                    var entityGuid = OutboxEntityId.FromValue(GetEntityId(entity));
                    approvalOutbox.Add(
                        WorkflowApprovalOutboxTemporalHandler.EventTypeName,
                        resolvedTenantId,
                        entityGuid,
                        entityVersion: 0,
                        workflowMessage);

                    logger.LogInformation(
                        "Enqueued WorkflowApprovalRequired outbox row for {EntityType} {EntityId} (Temporal delivery via relay)",
                        entity.EntityType, GetEntityId(entity));
                }
            }
            else
            {
                logger.LogDebug("Status change condition not met for {EntityType} {EntityId}. OldStatus={OldStatus}, NewStatus={NewStatus}. Expected transition into InProgress.",
                    entity.EntityType, GetEntityId(entity), oldStatus, newStatus);
            }

            if (newStatus is WorkflowStatus.Approved or WorkflowStatus.Rejected)
            {
                events.Add(new WorkflowCompletedEvent
                {
                    EntityType = entity.EntityType,
                    EntityId = GetEntityId(entity),
                    EntityName = GetEntityDisplayName(entity),
                    FinalStatus = newStatus,
                    CompletedBy = currentUser,
                    Comments = entity.WorkflowComments,
                    Module = GetModuleFor(entity),
                    EntityData = GetEntityData(entry),
                    TenantId = ResolveTenantIdForEntity(entity)
                });
            }
        }

        var auditableEntities = context.ChangeTracker.Entries<AuditableEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .ToList();

        var domainOutbox = serviceProvider.GetService<IOutbox>();
        foreach (var entry in auditableEntities)
        {
            var domainEvents = entry.Entity.PullDomainEvents().ToList();
            if (domainEvents.Count == 0)
                continue;

            if (IsAnonymous(entry.Entity))
                throw new InvalidOperationException(
                    $"SaveChanges aborted: {entry.Entity.GetType().Name} is an anonymous record and raised {domainEvents.Count} domain event(s). " +
                    "Its outbox row would carry the record id and the moment it was written, which ties the record to the request that made it.");

            if (domainOutbox is not null)
            {
                var entityId = OutboxEntityId.FromEntity(entry.Entity);
                var version = OutboxEntityId.ReadVersion(entry.Entity);
                foreach (var domainEvent in domainEvents)
                {
                    // The event is built before SaveChanges stamps the row.
                    var stamped = domainEvent;
                    if (string.IsNullOrWhiteSpace(stamped.TenantId))
                    {
                        if (stamped is DomainEvent settable)
                            settable.TenantId = entry.Entity.TenantId;
                        else if (stamped is BaseDomainEvent baseEvent)
                            stamped = baseEvent with { TenantId = entry.Entity.TenantId };
                    }
                    domainOutbox.Add(stamped, entityId, version);
                }

                logger.LogDebug(
                    "Enqueued {EventCount} domain event(s) from {EntityType} to OutboxMessages",
                    domainEvents.Count, entry.Entity.GetType().Name);
            }
            else
            {
                events.AddRange(domainEvents);
                logger.LogDebug(
                    "Collected {EventCount} domain event(s) from {EntityType} (IOutbox missing — deferred)",
                    domainEvents.Count, entry.Entity.GetType().Name);
            }
        }
    }



    private async Task ProcessWorkflowEntitiesAsync(List<IDomainEvent> events, CancellationToken cancellationToken,
        DbContext? context)
    {
        if (context == null) return;

        if (WorkflowEngineScope.IsActive)
        {
            logger.LogDebug("WorkflowEngineScope active — skipping workflow initiation/validation for engine status write.");
            return;
        }

        var configCacheService = serviceProvider.GetService<IWorkflowConfigCacheService>();
        var workflowService = serviceProvider.GetService<IWorkflowService>();
        var definitionProvider = serviceProvider.GetService<IWorkflowDefinitionProvider>();
        var approvalGate = serviceProvider.GetService<IWorkflowModuleApprovalGate>();
        if (configCacheService == null || workflowService == null) return;

        var currentUser = userContextService.GetUserId();
        var userRoles = userContextService.GetUserRoles();

        var workflowEntities = context.ChangeTracker.Entries<IWorkflowEnabled>()
            .Where(e => e.Entity.IsWorkflowEnabled && !IsAnonymous(e.Entity))
            .ToList();
        if (workflowEntities.Count == 0) return;

        var ownersWithModifiedOwned = CollectOwnersWithModifiedOwnedEntries(context);
        var removedValues = WorkflowFieldChangeDetector.RemovedOwnedValues(context);

        foreach (var entry in workflowEntities)
        {
            var entity = entry.Entity;
            var operation = entry.State switch
            {
                EntityState.Added => "CREATE",
                EntityState.Modified => "UPDATE",
                // EF leaves a document Unchanged when only an owned value such as Money was edited.
                EntityState.Unchanged when ownersWithModifiedOwned.Contains(entity)
                    && WorkflowFieldChangeDetector.DetectChangedFields(entry, removedValues).Count > 0 => "UPDATE",
                EntityState.Deleted => "DELETE",
                _ => null
            };

            if (operation == null) continue;

            var tenantId = ResolveTenantIdForEntity(entity);

            var gateModule = GetModuleFor(entity);
            var approvalState = approvalGate is null
                ? WorkflowApprovalGateState.On
                : await approvalGate.GetApprovalStateAsync(
                    tenantId,
                    gateModule,
                    entity.EntityType,
                    operation,
                    operation == "CREATE" ? GetWorkflowCodeFromEntity(entity) : null,
                    entity,
                    cancellationToken);

            if (approvalState == WorkflowApprovalGateState.Unavailable)
                throw new WorkflowApprovalStateUnavailableException(
                    tenantId, gateModule, entity.EntityType, operation);

            if (approvalState == WorkflowApprovalGateState.Off)
            {
                if (operation == "CREATE" && entry.Entity is AuditableEntity moduleOffAuditable)
                {
                    moduleOffAuditable.AsActive();
                    logger.LogDebug(
                        "Approval not required for tenant {TenantId} — keeping {EntityType} active on create",
                        tenantId, entity.EntityType);
                }

                continue;
            }

            var workflowInitiatedForCreate = false;
            EntityWorkflowConfig? entityWorkflowConfig = null;

            // UPDATE/DELETE ignore the stored WorkflowCode; it belongs to the create workflow.
            var presetCode = operation == "CREATE" ? GetWorkflowCodeFromEntity(entity) : null;
            string? workflowCode = presetCode;
            var skipWorkflowInitiation = false;
            var configMissing = false;

            if (string.IsNullOrWhiteSpace(gateModule))
                throw ModuleNotConfigured(tenantId, entity.EntityType, operation);

            var configLookup = await configCacheService.LookupEntityConfigAsync(gateModule, entity.EntityType, tenantId);
            if (configLookup.Status == WorkflowConfigLookupStatus.Unknown)
            {
                WorkflowApprovalGateMetrics.RecordStateUnreadable(
                    WorkflowApprovalGateMetrics.ConfigSource, gateModule, entity.EntityType, operation);
                throw new WorkflowApprovalStateUnavailableException(tenantId, gateModule, entity.EntityType, operation);
            }

            configMissing = configLookup.Status == WorkflowConfigLookupStatus.Absent;
            var config = configLookup.Config;
            if (!string.IsNullOrWhiteSpace(presetCode)
                && WorkflowInterceptDecisions.ConfigRequiresCreateApproval(config, entity)
                && !string.Equals(presetCode, config.CreateWorkflowCode, StringComparison.OrdinalIgnoreCase))
            {
                throw PresetCodeMismatch(tenantId, gateModule, entity.EntityType, presetCode, config.CreateWorkflowCode!);
            }

            entityWorkflowConfig = config;
            if (config != null && (string.IsNullOrWhiteSpace(presetCode) || WorkflowInterceptDecisions.ConfigRequiresCreateApproval(config, null)))
            {
                var changedFields = WorkflowFieldChangeDetector.DetectChangedFields(entry, removedValues);

                if (IsUserExcluded(config, currentUser, userRoles))
                    continue;

                if (operation == "UPDATE")
                {
                    var canEdit = await ValidateCanEditAsync(entity, config);
                    if (!canEdit.IsSuccess)
                    {
                        throw new InvalidOperationException(canEdit.Error!.Message);
                    }
                }

                if (entry.State == EntityState.Deleted)
                {
                    var canDelete = await ValidateCanDeleteAsync(entity, config);
                    if (!canDelete.IsSuccess)
                    {
                        throw new InvalidOperationException(canDelete.Error!.Message);
                    }
                }

                workflowCode = operation.ToUpperInvariant() switch
                {
                    "CREATE" when WorkflowInterceptDecisions.ShouldStartCreateWorkflow(config, entity)
                        => config.CreateWorkflowCode,
                    "UPDATE" when config.EnableWorkflowForUpdate
                        => WorkflowRouteResolver.ResolveUpdateRoute(config, changedFields, entity)?.WorkflowCode,
                    "DELETE" when config.EnableWorkflowForDelete
                        => WorkflowRouteResolver.ResolveDeleteRoute(config, changedFields, entity)?.WorkflowCode,
                    _ => null
                };

                // A config that yields no workflow code is authoritative: never fall back to a published definition.
                if (string.IsNullOrWhiteSpace(workflowCode))
                {
                    logger.LogDebug(
                        "No matching {Operation} workflow route for {EntityType}. Changed fields: {ChangedFields}",
                        operation, entity.EntityType, string.Join(", ", changedFields));
                    skipWorkflowInitiation = true;
                }
            }

            // UPDATE/DELETE never fall back to the by-entity definition: it resolves the CREATE workflow.
            if (operation is "UPDATE" or "DELETE" && string.IsNullOrWhiteSpace(workflowCode))
            {
                if (configMissing
                    && (await WorkflowModuleApprovalGate.ResolveWithoutConfigAsync(
                        configCacheService, definitionProvider, logger, tenantId, gateModule, entity.EntityType, operation, null, cancellationToken)).State
                    == WorkflowApprovalGateState.Unavailable)
                {
                    throw new WorkflowApprovalStateUnavailableException(tenantId, gateModule, entity.EntityType, operation);
                }

                skipWorkflowInitiation = true;
            }

            if (skipWorkflowInitiation)
            {
                continue;
            }

            PublishedWorkflowDefinition? publishedDefinition = null;
            WorkflowDefinition? resolvedDefinition = null;
            var definitionIsActive = false;

            if (!string.IsNullOrWhiteSpace(tenantId) && definitionProvider != null)
            {
                var definitionLookup = !string.IsNullOrWhiteSpace(workflowCode)
                    ? await definitionProvider.LookupPublishedDefinitionAsync(
                        tenantId, workflowCode, entity.EntityType, cancellationToken)
                    : await definitionProvider.LookupPublishedDefinitionByEntityTypeAsync(
                        tenantId, entity.EntityType, cancellationToken);

                if (definitionLookup.Status == WorkflowDefinitionLookupStatus.Unknown)
                {
                    WorkflowApprovalGateMetrics.RecordStateUnreadable(
                        WorkflowApprovalGateMetrics.DefinitionSource, gateModule, entity.EntityType, operation);
                    throw new WorkflowApprovalStateUnavailableException(tenantId, gateModule, entity.EntityType, operation);
                }

                publishedDefinition = definitionLookup.Definition;

                if (publishedDefinition != null)
                {
                    resolvedDefinition = publishedDefinition.Definition;
                    definitionIsActive = publishedDefinition.IsActive;
                    workflowCode ??= publishedDefinition.WorkflowCode;
                    logger.LogDebug(
                        "Central workflow definition found for tenant={TenantId}, EntityType={EntityType}, WorkflowCode={WorkflowCode}, IsActive={IsActive}",
                        tenantId, entity.EntityType, publishedDefinition.WorkflowCode, publishedDefinition.IsActive);
                }
            }

            if (definitionIsActive && resolvedDefinition != null)
            {
                logger.LogInformation("Initiating workflow for {EntityType} {Operation} with WorkflowCode={WorkflowCode}. Published definition is active.",
                    entity.EntityType, operation, workflowCode);

                if (!string.IsNullOrWhiteSpace(workflowCode))
                {
                    SetWorkflowCodeOnEntity(entity, workflowCode);
                    logger.LogDebug("Set WorkflowCode={WorkflowCode} on entity {EntityType}", workflowCode, entity.EntityType);
                }

                if (operation == "CREATE")
                {
                    if (entry.Entity is AuditableEntity auditableEntity)
                    {
                        auditableEntity.AsDraft();
                        logger.LogDebug("Set entity {EntityType} as Draft", entity.EntityType);
                    }

                    logger.LogDebug("Calling InitiateWorkflowAsync for {EntityType} CREATE operation. WorkflowCode={WorkflowCode}, CurrentWorkflowHistoryId={WorkflowHistoryId}",
                        entity.EntityType, workflowCode, entity.CurrentWorkflowHistoryId);

                    await workflowService.InitiateWorkflowAsync(entity, operation, resolvedDefinition);
                    workflowInitiatedForCreate = true;

                    logger.LogInformation("Successfully initiated workflow for {EntityType} {Operation}. WorkflowCode={WorkflowCode}, WorkflowStatus={WorkflowStatus}, CurrentWorkflowHistoryId={WorkflowHistoryId}",
                        entity.EntityType, operation, entity.WorkflowCode, entity.WorkflowStatus, entity.CurrentWorkflowHistoryId);
                }
                else if (operation == "UPDATE")
                {
                    if (WorkflowInterceptDecisions.ShouldInitiateWorkflowOnUpdate(entity))
                    {
                        logger.LogDebug("Calling InitiateWorkflowAsync for {EntityType} UPDATE operation. WorkflowCode={WorkflowCode}, CurrentWorkflowStatus={CurrentStatus}",
                            entity.EntityType, workflowCode, entity.WorkflowStatus);

                        await workflowService.InitiateWorkflowAsync(entity, operation, resolvedDefinition);

                        logger.LogInformation("Successfully initiated workflow for {EntityType} {Operation}. WorkflowCode={WorkflowCode}, WorkflowStatus={WorkflowStatus}, CurrentWorkflowHistoryId={WorkflowHistoryId}",
                            entity.EntityType, operation, entity.WorkflowCode, entity.WorkflowStatus, entity.CurrentWorkflowHistoryId);
                    }
                    else
                    {
                        logger.LogDebug(
                            "Skipping workflow initiation for {EntityType} UPDATE. WorkflowStatus={Status}",
                            entity.EntityType, entity.WorkflowStatus);
                    }
                }
                else if (operation == "DELETE" && !string.IsNullOrWhiteSpace(workflowCode))
                {
                    logger.LogDebug("Calling InitiateWorkflowAsync for {EntityType} DELETE operation. WorkflowCode={WorkflowCode}",
                        entity.EntityType, workflowCode);

                    await workflowService.InitiateWorkflowAsync(entity, operation, resolvedDefinition);

                    logger.LogInformation("Successfully initiated workflow for {EntityType} {Operation}. WorkflowCode={WorkflowCode}, WorkflowStatus={WorkflowStatus}, CurrentWorkflowHistoryId={WorkflowHistoryId}",
                        entity.EntityType, operation, entity.WorkflowCode, entity.WorkflowStatus, entity.CurrentWorkflowHistoryId);
                }
            }
            else if (publishedDefinition != null && !publishedDefinition.IsActive)
            {
                logger.LogWarning("Workflow definition found for {EntityType} WorkflowCode={WorkflowCode} but IsActive=false. Skipping workflow initiation.",
                    entity.EntityType, workflowCode);

                if (operation == "CREATE" && WorkflowInterceptDecisions.ConfigRequiresCreateApproval(entityWorkflowConfig, null))
                {
                    throw new InvalidOperationException(
                        $"Workflow approval is required for {entity.EntityType} create (workflow code: {entityWorkflowConfig!.CreateWorkflowCode}), " +
                        "but no active published workflow definition was found. Ensure Platform workflow templates are published for this tenant.");
                }

                if (operation == "CREATE"
                    && configMissing
                    && (await WorkflowModuleApprovalGate.ResolveWithoutConfigAsync(
                        configCacheService, definitionProvider, logger, tenantId, gateModule, entity.EntityType, operation, presetCode, cancellationToken)).State
                    == WorkflowApprovalGateState.Unavailable)
                {
                    throw new WorkflowApprovalStateUnavailableException(tenantId, gateModule, entity.EntityType, operation);
                }

                if (operation == "CREATE" && entry.Entity is AuditableEntity auditableEntity)
                {
                    auditableEntity.AsActive();
                    logger.LogDebug("No active workflow definition for {EntityType}. Keeping entity active on create.", entity.EntityType);
                }
            }
            else if (resolvedDefinition == null)
            {
                logger.LogDebug("Published workflow definition not found. Falling back to ShouldTriggerWorkflow check for {EntityType} {Operation}",
                    entity.EntityType, operation);

                var shouldTrigger = await workflowService.ShouldTriggerWorkflow(entity, operation, gateModule);
                logger.LogDebug("ShouldTriggerWorkflow returned {ShouldTrigger} for {EntityType} {Operation} in module {Module}",
                    shouldTrigger, entity.EntityType, operation, gateModule);

                if (shouldTrigger)
                {
                    if (string.IsNullOrWhiteSpace(workflowCode))
                    {
                        var fallbackLookup = await configCacheService.LookupEntityConfigAsync(gateModule, entity.EntityType, tenantId);
                        if (fallbackLookup.Status == WorkflowConfigLookupStatus.Unknown)
                        {
                            WorkflowApprovalGateMetrics.RecordStateUnreadable(
                                WorkflowApprovalGateMetrics.ConfigSource, gateModule, entity.EntityType, operation);
                            throw new WorkflowApprovalStateUnavailableException(tenantId, gateModule, entity.EntityType, operation);
                        }

                        workflowCode = operation == "CREATE" ? fallbackLookup.Config?.CreateWorkflowCode : null;
                        entityWorkflowConfig ??= fallbackLookup.Config;
                    }

                    logger.LogInformation("Workflow should be triggered for {EntityType} {Operation}. Initiating workflow without EntityWorkflowStep. WorkflowCode={WorkflowCode}",
                        entity.EntityType, operation, workflowCode);

                    if (operation == "CREATE")
                    {
                        if (entry.Entity is AuditableEntity auditableEntity)
                        {
                            auditableEntity.AsDraft();
                            logger.LogDebug("Set entity {EntityType} as Draft", entity.EntityType);
                        }

                        if (!string.IsNullOrWhiteSpace(workflowCode))
                        {
                            SetWorkflowCodeOnEntity(entity, workflowCode);
                            logger.LogDebug("Set WorkflowCode={WorkflowCode} on entity {EntityType} (fallback path)", workflowCode, entity.EntityType);
                        }

                        logger.LogDebug("Calling InitiateWorkflowAsync (fallback path) for {EntityType} CREATE operation", entity.EntityType);

                        await workflowService.InitiateWorkflowAsync(entity, operation);
                        workflowInitiatedForCreate = true;

                        logger.LogInformation("Successfully initiated workflow (fallback path) for {EntityType} {Operation}. WorkflowCode={WorkflowCode}, WorkflowStatus={WorkflowStatus}, CurrentWorkflowHistoryId={WorkflowHistoryId}",
                            entity.EntityType, operation, entity.WorkflowCode, entity.WorkflowStatus, entity.CurrentWorkflowHistoryId);
                    }
                    else if (operation == "UPDATE" && WorkflowInterceptDecisions.ShouldInitiateWorkflowOnUpdate(entity))
                    {
                        if (!string.IsNullOrWhiteSpace(workflowCode))
                        {
                            SetWorkflowCodeOnEntity(entity, workflowCode);
                            logger.LogDebug("Set WorkflowCode={WorkflowCode} on entity {EntityType} (fallback path)", workflowCode, entity.EntityType);
                        }

                        logger.LogDebug("Calling InitiateWorkflowAsync (fallback path) for {EntityType} UPDATE operation", entity.EntityType);

                        await workflowService.InitiateWorkflowAsync(entity, operation);

                        logger.LogInformation("Successfully initiated workflow (fallback path) for {EntityType} {Operation}. WorkflowCode={WorkflowCode}, WorkflowStatus={WorkflowStatus}, CurrentWorkflowHistoryId={WorkflowHistoryId}",
                            entity.EntityType, operation, entity.WorkflowCode, entity.WorkflowStatus, entity.CurrentWorkflowHistoryId);
                    }
                }
                else
                {
                    logger.LogDebug("Workflow should not be triggered for {EntityType} {Operation}. Skipping workflow initiation.",
                        entity.EntityType, operation);

                    if (operation == "CREATE" && entry.Entity is AuditableEntity auditableEntity)
                    {
                        auditableEntity.AsActive();
                        logger.LogDebug("No workflow trigger configured for {EntityType} create. Keeping entity active.", entity.EntityType);
                    }
                }
            }

            if (operation == "CREATE" && !workflowInitiatedForCreate && entry.Entity is AuditableEntity createAuditableEntity)
            {
                if (WorkflowInterceptDecisions.ConfigRequiresCreateApproval(entityWorkflowConfig, null))
                {
                    throw new InvalidOperationException(
                        $"Workflow approval is required for {entity.EntityType} create (workflow code: {entityWorkflowConfig!.CreateWorkflowCode}), " +
                        "but the approval workflow could not be started. Ensure workflow configuration and published definitions exist for this tenant.");
                }

                createAuditableEntity.AsActive();
                logger.LogDebug("Create operation for {EntityType} finished without workflow initiation. Enforced active status.", entity.EntityType);
            }
        }

        foreach (var created in workflowEntities.Where(e => e.State == EntityState.Added))
        {
            if (created.Entity.WorkflowStatus == WorkflowStatus.NotStarted
                && !string.IsNullOrWhiteSpace(created.Entity.WorkflowCode))
            {
                created.Entity.WorkflowCode = null;
            }
        }
    }

    private WorkflowPresetCodeMismatchException PresetCodeMismatch(
        string tenantId, string module, string entityType, string presetCode, string configuredCode)
    {
        logger.LogError(
            "{EntityType} create carries WorkflowCode {PresetCode} but tenant {TenantId} requires {ConfiguredCode} — refusing",
            entityType, presetCode, tenantId, configuredCode);
        WorkflowApprovalGateMetrics.RecordPresetCodeMismatch(module, entityType, "CREATE");
        return new WorkflowPresetCodeMismatchException(tenantId, module, entityType, presetCode, configuredCode);
    }

    private WorkflowApprovalStateUnavailableException ModuleNotConfigured(string tenantId, string entityType, string operation)
    {
        logger.LogError(
            "Workflow:Module is not configured for {EntityType} (tenant {TenantId}) — refusing {Operation}",
            entityType, tenantId, operation);
        WorkflowApprovalGateMetrics.RecordStateUnreadable(
            WorkflowApprovalGateMetrics.ModuleUnresolved, null, entityType, operation);
        return new WorkflowApprovalStateUnavailableException(tenantId, null, entityType, operation);
    }

    private string ResolveTenantIdForEntity(IWorkflowEnabled entity)
    {
        var tenantId = userContextService?.GetTenantId() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(tenantId))
            return tenantId;

        if (entity is AuditableEntity auditableEntity && !string.IsNullOrWhiteSpace(auditableEntity.TenantId))
            return auditableEntity.TenantId;

        return string.Empty;
    }

    private string? GetWorkflowCodeFromEntity(IWorkflowEnabled entity)
    {
        try
        {
            var entityType = entity.GetType();
            var workflowCodeProperty = entityType.GetProperty("WorkflowCode");
            if (workflowCodeProperty != null)
            {
                return workflowCodeProperty.GetValue(entity)?.ToString();
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    private void SetWorkflowCodeOnEntity(IWorkflowEnabled entity, string workflowCode)
    {
        try
        {
            var entityType = entity.GetType();
            var workflowCodeProperty = entityType.GetProperty("WorkflowCode");
            if (workflowCodeProperty != null && workflowCodeProperty.CanWrite)
            {
                workflowCodeProperty.SetValue(entity, workflowCode);
                logger.LogDebug("Auto-set WorkflowCode={WorkflowCode} on entity {EntityType}",
                    workflowCode, entity.EntityType);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to set WorkflowCode on entity {EntityType}", entity.EntityType);
        }
    }

    private bool IsUserExcluded(EntityWorkflowConfig config, string currentUser, List<string> userRoles)
    {
        if (config.ExcludeUsers.Contains(currentUser))
            return true;

        return userRoles.Any(role => config.ExcludeRoles.Contains(role));
    }

    private Task<Result> ValidateCanEditAsync(IWorkflowEnabled entity, EntityWorkflowConfig config)
    {
        if (!entity.CanBeEdited())
        {
            return Task.FromResult(Result.WithFailure(new Error(
                "WorkflowValidation.CannotEdit",
                $"Entity cannot be edited in current workflow status: {entity.WorkflowStatus}")));
        }

        return Task.FromResult(Result.WithSuccess());
    }

    private Task<Result> ValidateCanDeleteAsync(IWorkflowEnabled entity, EntityWorkflowConfig config)
    {
        if (!entity.CanBeDeleted())
        {
            return Task.FromResult(Result.WithFailure(new Error(
                "WorkflowValidation.CannotDelete",
                $"Entity cannot be deleted in current workflow status: {entity.WorkflowStatus}")));
        }

        return Task.FromResult(Result.WithSuccess());
    }

    protected virtual string GetModuleFromConfiguration()
    {
        if (configuration == null)
        {
            logger.LogError("IConfiguration not available. Cannot determine module name.");
            return string.Empty;
        }

        var module = configuration["Workflow:Module"]
                  ?? configuration["Workflow:ModuleCategory"]
                  ?? configuration["Workflow:ModuleName"];

        if (string.IsNullOrWhiteSpace(module))
        {
            logger.LogError("Workflow:Module not configured in appsettings.json. Saves of workflow-enabled entities will be refused.");
            return string.Empty;
        }

        return module;
    }

    protected virtual string GetModuleName() => GetModuleFromConfiguration();

    /// <summary>Opt in only after validating the persisted subject against its authenticated company.</summary>
    protected virtual Task<string?> ResolveWorkflowCompanyAsync(
        DbContext context, IWorkflowEnabled entity, string tenantId, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);

    protected virtual string GetModuleFor(IWorkflowEnabled entity) => GetModuleFromConfiguration();

    protected virtual string GetEntityId(IWorkflowEnabled entity) =>
        entity.GetType().GetProperty("Id")?.GetValue(entity)?.ToString() ?? "";

    protected virtual string GetEntityDisplayName(IWorkflowEnabled entity) =>
        WorkflowEntityChangeSnapshot.GetDisplayName(entity)
        ?? entity.EntityType;

    protected virtual Dictionary<string, object> GetEntityData(EntityEntry<IWorkflowEnabled> entry) =>
        WorkflowEntityChangeSnapshot.Capture(entry);

    private static List<Guid>? ResolveExcludedApproverEmployeeIds(IWorkflowEnabled entity)
    {
        if (entity is not IWorkflowConflictExclusionProvider provider)
            return null;

        var ids = provider.GetExcludedApproverEmployeeIds();
        if (ids is null)
            return null;

        var filtered = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        return filtered.Count > 0 ? filtered : null;
    }

    private void ClearPendingDomainEvents(DbContext context)
    {
        var tracked = context.ChangeTracker.Entries<AuditableEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .ToList();
        foreach (var entry in tracked)
        {
            if (entry.Entity.HasDomainEvents)
                entry.Entity.ClearDomainEvents();
        }
    }
}
