namespace QimErp.Shared.Common.Services.Workflow;

public interface IWorkflowDefinitionCacheWriter
{
    Task WriteAsync(PublishedWorkflowDefinition definition, CancellationToken cancellationToken = default);

    Task RemoveAsync(
        string tenantId,
        string workflowCode,
        string entityType,
        CancellationToken cancellationToken = default);
}
