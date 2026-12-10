using QimErp.Shared.Common.Sync;

namespace QimErp.Shared.Common.Activities;

public static class AdminDataSyncBatch
{
    public const string ActivityPrefix = "SyncAdminDataBatch:";

    /// <summary>consumedEntityTypes are the entity types the module mirrors; others are Skipped NotApplicable. Null means all.</summary>
    public static Task<BulkSyncResult> RunAsync(
        IAdminDataSyncActivity activity,
        AdminDataBatchRequest request,
        DbContext db,
        string moduleKey,
        string ambientTenantId,
        ILogger logger,
        CancellationToken ct,
        IReadOnlyCollection<AdminEntityType>? consumedEntityTypes = null)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(request);

        if (!ModuleSyncActivityGuard.ShouldProcess(moduleKey, request.SelectedModules))
            return Task.FromResult(AllItems(request, BulkSyncReasons.NotInScope, skipped: true));

        if (string.IsNullOrWhiteSpace(ambientTenantId)
            || !string.Equals(request.TenantId, ambientTenantId, StringComparison.Ordinal))
            return Task.FromResult(AllItems(request, BulkSyncReasons.TenantMismatch, skipped: false));

        return BulkSyncRunner.RunAsync(
            request.Items,
            item => item.EntityId,
            async (item, token) =>
            {
                if (!string.Equals(item.TenantId, request.TenantId, StringComparison.Ordinal))
                    throw new BulkSyncItemException(BulkSyncReasons.TenantMismatch, retryable: false);

                if (consumedEntityTypes is not null && !consumedEntityTypes.Contains(item.EntityType))
                    return BulkSyncItemOutcome.Skip(BulkSyncReasons.NotApplicable);

                item.SelectedModules = request.SelectedModules;

                switch (item.EntityType)
                {
                    case AdminEntityType.JobTitle:
                        await activity.SyncJobTitleAsync(item, token);
                        break;
                    case AdminEntityType.JobStatus:
                        await activity.SyncJobStatusAsync(item, token);
                        break;
                    case AdminEntityType.OrganizationalUnit:
                        await activity.SyncOrganizationalUnitAsync(item, token);
                        break;
                    case AdminEntityType.Station:
                        await activity.SyncStationAsync(item, token);
                        break;
                    case AdminEntityType.Rank:
                        await activity.SyncRankAsync(item, token);
                        break;
                    default:
                        return BulkSyncItemOutcome.Skip(BulkSyncReasons.NotApplicable);
                }

                return BulkSyncItemOutcome.Processed;
            },
            db,
            logger,
            ct);
    }

    private static BulkSyncResult AllItems(AdminDataBatchRequest request, string reason, bool skipped)
    {
        var entries = request.Items
            .Select(item => new BulkSyncItemFailure(item.EntityId, reason, Retryable: false))
            .ToList();

        return skipped
            ? new BulkSyncResult { Skipped = entries }
            : new BulkSyncResult { Failed = entries };
    }
}
