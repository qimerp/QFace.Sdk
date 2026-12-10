namespace QimErp.Shared.Common.Services.Workflow;

public interface IWorkflowValidationService
{
    Task<Result> ValidateCanEditAsync(IWorkflowEnabled entity);
    Task<Result> ValidateCanDeleteAsync(IWorkflowEnabled entity);
    Task<Result> ValidateCanCreateAsync(string entityType);
    Task<bool> RequiresApprovalAsync(IWorkflowEnabled entity, string operation);
}

#pragma warning disable CS9113
public class WorkflowValidationService(
    IWorkflowConfigCacheService configCacheService,
    IWorkflowService workflowService,
    ICurrentUserService currentUserService,
    ILogger<WorkflowValidationService> logger,
    IConfiguration? configuration = null) : IWorkflowValidationService
#pragma warning restore CS9113
{
    public Task<Result> ValidateCanEditAsync(IWorkflowEnabled entity)
    {
        if (!entity.CanBeEdited())
        {
            return Task.FromResult(Result.WithFailure(new Error(
                "WorkflowValidation.CannotEdit",
                $"Entity cannot be edited in current workflow status: {entity.WorkflowStatus}")));
        }

        return Task.FromResult(Result.WithSuccess());
    }

    public Task<Result> ValidateCanDeleteAsync(IWorkflowEnabled entity)
    {
        if (!entity.CanBeDeleted())
        {
            return Task.FromResult(Result.WithFailure(new Error(
                "WorkflowValidation.CannotDelete",
                $"Entity cannot be deleted in current workflow status: {entity.WorkflowStatus}")));
        }

        return Task.FromResult(Result.WithSuccess());
    }

    public Task<Result> ValidateCanCreateAsync(string entityType)
    {
        return Task.FromResult(Result.WithSuccess());
    }

    /// <summary>Uses the service-wide <c>Workflow:Module</c>; interceptors that map entities to other modules must use their own mapping.</summary>
    public async Task<bool> RequiresApprovalAsync(IWorkflowEnabled entity, string operation)
    {
        var module = configuration?["Workflow:Module"]
                     ?? configuration?["Workflow:ModuleCategory"]
                     ?? configuration?["Workflow:ModuleName"];

        if (string.IsNullOrWhiteSpace(module))
        {
            var tenantId = currentUserService.GetTenantId();
            logger.LogError(
                "Workflow:Module is not configured; cannot decide whether {EntityType} {Operation} needs approval — refusing",
                entity.EntityType, operation);
            WorkflowApprovalGateMetrics.RecordStateUnreadable(
                WorkflowApprovalGateMetrics.ModuleUnresolved, null, entity.EntityType, operation);
            throw new WorkflowApprovalStateUnavailableException(tenantId ?? string.Empty, null, entity.EntityType, operation);
        }

        return await workflowService.ShouldTriggerWorkflow(entity, operation, module);
    }
}