namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>First matching route wins; no match means no workflow (there is no fallback code). Switched on with no routes at all is refused.</summary>
public static class WorkflowRouteResolver
{
    public static WorkflowOperationRoute? ResolveUpdateRoute(
        EntityWorkflowConfig config,
        IReadOnlySet<string> changedFields,
        IWorkflowEnabled entity)
    {
        if (!config.EnableWorkflowForUpdate)
            return null;

        return ResolveRoute(config.UpdateWorkflowRoutes, changedFields, entity);
    }

    public static WorkflowOperationRoute? ResolveDeleteRoute(
        EntityWorkflowConfig config,
        IReadOnlySet<string> changedFields,
        IWorkflowEnabled entity)
    {
        if (!config.EnableWorkflowForDelete)
            return null;

        return ResolveRoute(config.DeleteWorkflowRoutes, changedFields, entity);
    }

    private static WorkflowOperationRoute? ResolveRoute(
        List<WorkflowOperationRoute> routes,
        IReadOnlySet<string> changedFields,
        IWorkflowEnabled entity)
    {
        if (routes.Count == 0)
            throw WorkflowTriggerConditionException.MissingWorkflow(entity);

        foreach (var route in routes.OrderBy(r => r.Priority))
        {
            if (!RouteMatches(route, changedFields, entity))
                continue;

            return string.IsNullOrWhiteSpace(route.WorkflowCode)
                ? throw WorkflowTriggerConditionException.MissingWorkflow(entity)
                : route;
        }

        return null;
    }

    private static bool RouteMatches(
        WorkflowOperationRoute route,
        IReadOnlySet<string> changedFields,
        IWorkflowEnabled entity)
    {
        if (route.SignificantFields.Count > 0)
        {
            var hasFieldOverlap = route.SignificantFields.Any(field =>
                changedFields.Contains(field));

            if (!hasFieldOverlap)
                return false;
        }

        return WorkflowTriggerConditionEvaluator.EvaluateAll(entity, route.Conditions);
    }
}
