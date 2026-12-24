using QimErp.Shared.Common.Services.MultiTenancy;

namespace QimErp.Shared.Common.Services.Workflow;

internal static class WorkflowDocumentCompany
{
    public static void ApplyOrRefuse(IWorkflowEnabled document, WorkflowEventMessage message, ILogger logger)
    {
        if (document is AuditableEntity row && !string.IsNullOrWhiteSpace(row.CompanyId))
            message.CompanyId = row.CompanyId;

        if (!string.IsNullOrWhiteSpace(message.CompanyId)
            || document is ITenantWideEntity
            || WorkflowCompanyOptionalTypes.Contains(message.Module, message.EntityType))
            return;

        if (CompanyContext.CurrentScope.MultiCompanyEnabled)
            throw new WorkflowCompanyMissingException(message.TenantId, message.Module, message.EntityType);

        logger.LogInformation(
            "Approval for {EntityType} {EntityId} in module {Module} is sent without a company; no multi-company context was active (TenantId={TenantId})",
            message.EntityType, message.EntityId, message.Module, message.TenantId);
    }
}
