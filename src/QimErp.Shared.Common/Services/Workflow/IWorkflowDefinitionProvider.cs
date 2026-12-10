namespace QimErp.Shared.Common.Services.Workflow;

public interface IWorkflowDefinitionProvider
{
    /// <summary>Returns null on a read failure; approval decisions must use <see cref="LookupPublishedDefinitionAsync"/>.</summary>
    Task<PublishedWorkflowDefinition?> GetPublishedDefinitionAsync(
        string tenantId,
        string workflowCode,
        string entityType,
        CancellationToken cancellationToken = default);

    /// <summary>Returns null on a read failure; approval decisions must use <see cref="LookupPublishedDefinitionByEntityTypeAsync"/>.</summary>
    Task<PublishedWorkflowDefinition?> GetPublishedDefinitionByEntityTypeAsync(
        string tenantId,
        string entityType,
        CancellationToken cancellationToken = default);

    /// <summary>Override this: the default implementation cannot report <see cref="WorkflowDefinitionLookupStatus.Unknown"/>.</summary>
    async Task<WorkflowDefinitionLookup> LookupPublishedDefinitionAsync(
        string tenantId,
        string workflowCode,
        string entityType,
        CancellationToken cancellationToken = default)
    {
        var definition = await GetPublishedDefinitionAsync(tenantId, workflowCode, entityType, cancellationToken);
        return definition is null ? WorkflowDefinitionLookup.Absent : WorkflowDefinitionLookup.Found(definition);
    }

    /// <summary>Override this: the default implementation cannot report <see cref="WorkflowDefinitionLookupStatus.Unknown"/>.</summary>
    async Task<WorkflowDefinitionLookup> LookupPublishedDefinitionByEntityTypeAsync(
        string tenantId,
        string entityType,
        CancellationToken cancellationToken = default)
    {
        var definition = await GetPublishedDefinitionByEntityTypeAsync(tenantId, entityType, cancellationToken);
        return definition is null ? WorkflowDefinitionLookup.Absent : WorkflowDefinitionLookup.Found(definition);
    }
}
