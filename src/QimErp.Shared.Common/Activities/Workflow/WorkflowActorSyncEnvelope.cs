namespace QimErp.Shared.Common.Activities.Workflow;

/// <summary>Ids-only: never put names or emails on this contract; Platform hydrates them from the People sync projection.</summary>
public sealed class WorkflowActorSyncEnvelope
{
    public WorkflowActorSourceType SourceType { get; set; }

    public Guid SourceId { get; set; }

    public string TenantId { get; set; } = string.Empty;

    public long? Version { get; set; }
}
