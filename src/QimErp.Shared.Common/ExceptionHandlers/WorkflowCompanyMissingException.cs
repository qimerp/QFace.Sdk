using QimErp.Shared.Common.Services.Workflow;

namespace QimErp.Shared.Common.ExceptionHandlers;

/// <summary>Permanent until the document gets a company: in a tenant with several companies its approval would be visible to all of them.</summary>
public sealed class WorkflowCompanyMissingException(string tenantId, string module, string entityType)
    : WorkflowTriggerConditionException(
        $"This {entityType.Humanize(LetterCasing.LowerCase)} has no company. Set its company, then submit again.",
        tenantId, entityType, isDocumentIncomplete: true)
{
    public string Module { get; } = module;
}
