using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Workflow;

/// <summary>Producers schedule the ids-only V2 methods; the fat <see cref="WorkflowActorChangedEvent"/> methods remain only for backfill and unmigrated callers.</summary>
public interface IWorkflowActorSyncActivity
{
    [Activity]
    Task SyncActorCreatedAsync(WorkflowActorChangedEvent actor);

    [Activity]
    Task SyncActorUpdatedAsync(WorkflowActorChangedEvent actor);

    [Activity]
    Task SyncActorCreatedV2Async(WorkflowActorSyncEnvelope envelope);

    [Activity]
    Task SyncActorUpdatedV2Async(WorkflowActorSyncEnvelope envelope);

    [Activity]
    Task SyncActorDeletedAsync(
        WorkflowActorSourceType sourceType,
        Guid sourceId,
        string tenantId,
        string? email);
}
