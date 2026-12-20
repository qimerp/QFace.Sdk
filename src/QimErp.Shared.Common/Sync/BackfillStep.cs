namespace QimErp.Shared.Common.Sync;

/// <summary>Each backfill activity should return an <c>InstallSyncStepResult</c> shape so IAM can persist a per-entity breakdown.</summary>
public sealed record BackfillStep(
    SyncType SyncType,
    string StepName,
    string TaskQueue,
    string[] EntityKinds);
