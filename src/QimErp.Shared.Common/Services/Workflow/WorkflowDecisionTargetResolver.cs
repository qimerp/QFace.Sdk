using Temporalio.Exceptions;

namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Stable error types raised when a workflow decision cannot be applied.</summary>
public static class WorkflowDecisionErrors
{
    public const string InvalidEntityId = "WorkflowDecisionInvalidEntityId";
    public const string MissingEntityType = "WorkflowDecisionMissingEntityType";
    public const string UnsupportedEntityType = "WorkflowDecisionUnsupportedEntityType";
    public const string EntityNotFound = "WorkflowDecisionEntityNotFound";
    public const string MissingWorkflowCode = "WorkflowDecisionMissingWorkflowCode";
    public const string DefinitionNotFound = "WorkflowDecisionDefinitionNotFound";
    public const string StepNotFound = "WorkflowDecisionStepNotFound";

    public static ApplicationFailureException Failure(string errorType, string message) =>
        new(message, errorType: errorType, nonRetryable: true);
}

internal sealed record WorkflowDecisionTarget(
    Guid EntityId,
    IWorkflowEnabled Entity,
    string WorkflowCode,
    WorkflowDefinition Definition);

internal static class WorkflowDecisionTargetResolver
{
    private static readonly MethodInfo FindEntityMethod =
        typeof(WorkflowDecisionTargetResolver).GetMethod(nameof(FindEntityAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static async Task<WorkflowDecisionTarget> ResolveAsync(
        DbContext context,
        IWorkflowDefinitionProvider definitionProvider,
        string? entityIdValue,
        string? entityTypeName,
        string? eventWorkflowCode,
        string? tenantId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(entityIdValue) || !Guid.TryParse(entityIdValue, out var entityId))
            throw WorkflowDecisionErrors.Failure(WorkflowDecisionErrors.InvalidEntityId, "The workflow decision has no valid entity id.");

        if (string.IsNullOrWhiteSpace(entityTypeName))
            throw WorkflowDecisionErrors.Failure(WorkflowDecisionErrors.MissingEntityType, "The workflow decision has no entity type.");

        var clrType = context.Model.GetEntityTypes()
            .Select(t => t.ClrType)
            .FirstOrDefault(t => string.Equals(t.Name, entityTypeName, StringComparison.OrdinalIgnoreCase));

        if (clrType is null || !typeof(IWorkflowEnabled).IsAssignableFrom(clrType) || clrType.GetProperty("Id")?.PropertyType != typeof(Guid))
            throw WorkflowDecisionErrors.Failure(WorkflowDecisionErrors.UnsupportedEntityType,
                $"Entity type '{entityTypeName}' is not a workflow-enabled entity in {context.GetType().Name}.");

        var lookup = (Task<IWorkflowEnabled?>)FindEntityMethod.MakeGenericMethod(clrType)
            .Invoke(null, [context, entityId, cancellationToken])!;
        var entity = await lookup
            ?? throw WorkflowDecisionErrors.Failure(WorkflowDecisionErrors.EntityNotFound,
                $"{entityTypeName} {entityId} was not found.");

        var workflowCode = string.IsNullOrWhiteSpace(eventWorkflowCode) ? entity.WorkflowCode : eventWorkflowCode;
        if (string.IsNullOrWhiteSpace(workflowCode))
            throw WorkflowDecisionErrors.Failure(WorkflowDecisionErrors.MissingWorkflowCode,
                $"{entityTypeName} {entityId} has no workflow code.");

        var definition = await FindLocalDefinitionAsync(context, workflowCode, entityTypeName, cancellationToken);
        if (definition is null && !string.IsNullOrWhiteSpace(tenantId))
        {
            var published = await definitionProvider.GetPublishedDefinitionAsync(tenantId, workflowCode, entityTypeName, cancellationToken);
            definition = published?.Definition;
        }

        if (definition is null)
            throw WorkflowDecisionErrors.Failure(WorkflowDecisionErrors.DefinitionNotFound,
                $"No workflow definition for {workflowCode} on {entityTypeName}.");

        return new WorkflowDecisionTarget(entityId, entity, workflowCode, definition);
    }

    public static WorkflowStep RequireStep(WorkflowDefinition definition, string workflowCode, string? stepCode)
    {
        var step = string.IsNullOrWhiteSpace(stepCode)
            ? definition.Steps.MinBy(s => s.Order)
            : definition.Steps.FirstOrDefault(s => s.StepCode == stepCode) ?? definition.Steps.MinBy(s => s.Order);

        return step ?? throw WorkflowDecisionErrors.Failure(WorkflowDecisionErrors.StepNotFound,
            $"Workflow {workflowCode} has no step {stepCode}.");
    }

    public static async Task SaveEngineWriteAsync(DbContext context, IWorkflowEnabled entity, CancellationToken cancellationToken)
    {
        var entry = context.Entry(entity);
        if (entry.State == EntityState.Detached)
            context.Update(entity);
        else
            entry.State = EntityState.Modified;

        // Engine status write: the save-changes interceptor must not treat it as a user update and re-initiate the workflow.
        using (WorkflowEngineScope.Enter())
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<IWorkflowEnabled?> FindEntityAsync<TEntity>(DbContext context, Guid entityId, CancellationToken cancellationToken)
        where TEntity : class
        => await context.Set<TEntity>().FirstOrDefaultAsync(e => EF.Property<Guid>(e, "Id") == entityId, cancellationToken) as IWorkflowEnabled;

    private static async Task<WorkflowDefinition?> FindLocalDefinitionAsync(
        DbContext context, string workflowCode, string entityType, CancellationToken cancellationToken)
    {
        if (context.Model.FindEntityType(typeof(EntityWorkflowStep)) is null)
            return null;

        var step = await context.Set<EntityWorkflowStep>()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.WorkflowCode == workflowCode &&
                                      e.EntityType == entityType &&
                                      e.IsActive &&
                                      e.DataStatus == DataState.Active, cancellationToken);
        return step?.WorkflowDefinition;
    }
}
