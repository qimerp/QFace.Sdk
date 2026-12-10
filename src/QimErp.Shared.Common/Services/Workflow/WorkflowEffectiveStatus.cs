namespace QimErp.Shared.Common.Services.Workflow;

public static class WorkflowEffectiveStatus
{
    /// <summary>Approved, or a legacy direct write made without workflow.</summary>
    public static bool IsEffective(IWorkflowEnabled entity) =>
        entity.WorkflowStatus is WorkflowStatus.Approved or WorkflowStatus.NotStarted;

    public static bool IsPending(IWorkflowEnabled entity) =>
        entity.WorkflowStatus == WorkflowStatus.InProgress;

    public static bool IsBusinessEffective(IWorkflowEnabled entity) =>
        entity is IWorkflowDeferredActivation deferred
            ? deferred.IsEffective
            : IsEffective(entity);
}
