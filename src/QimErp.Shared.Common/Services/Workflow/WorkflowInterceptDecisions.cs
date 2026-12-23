namespace QimErp.Shared.Common.Services.Workflow;

public static class WorkflowInterceptDecisions
{
    public static bool ShouldInitiateWorkflowOnUpdate(IWorkflowEnabled entity) =>
        entity.WorkflowStatus is WorkflowStatus.NotStarted
            or WorkflowStatus.Rejected
            or WorkflowStatus.Approved
            or WorkflowStatus.Returned;

    public static bool IsUpdateWorkflowBlockedByStatus(IWorkflowEnabled entity) =>
        entity.WorkflowStatus == WorkflowStatus.InProgress;

    public static bool ShouldStartCreateWorkflow(EntityWorkflowConfig config, IWorkflowEnabled entity) =>
        ConfigRequiresCreateApproval(config, entity);

    /// <summary>
    /// Without an entity the trigger conditions cannot be evaluated and are treated as met.
    /// Throws <see cref="WorkflowTriggerConditionException"/> when approval is switched on but cannot be decided.
    /// </summary>
    public static bool ConfigRequiresCreateApproval(
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] EntityWorkflowConfig? config,
        IWorkflowEnabled? entity)
    {
        if (config is not { EnableWorkflowForCreate: true })
            return false;
        if (string.IsNullOrWhiteSpace(config.CreateWorkflowCode))
            throw WorkflowTriggerConditionException.MissingWorkflow(entity);

        return entity is null || WorkflowTriggerConditionEvaluator.EvaluateAll(entity, config.CreateTriggerConditions);
    }
}
