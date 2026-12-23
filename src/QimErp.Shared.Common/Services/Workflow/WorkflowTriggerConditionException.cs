namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Permanent: approval is switched on but its rules cannot be checked; retrying cannot succeed. The message names the rule, never the document's values.</summary>
public sealed class WorkflowTriggerConditionException : Exception
{
    private WorkflowTriggerConditionException(string message, string? tenantId, string? entityType, bool isDocumentIncomplete)
        : base(message)
    {
        TenantId = tenantId;
        EntityType = entityType;
        IsDocumentIncomplete = isDocumentIncomplete;
    }

    public string? TenantId { get; }
    public string? EntityType { get; }

    /// <summary>True when filling in the document is enough; false when an administrator must correct the settings.</summary>
    public bool IsDocumentIncomplete { get; }

    public static WorkflowTriggerConditionException BrokenRule(IWorkflowEnabled document, string problem) =>
        new($"The approval settings for {document.EntityType} need correcting, so nothing was saved. {problem}",
            TenantOf(document), document.EntityType, false);

    public static WorkflowTriggerConditionException MissingWorkflow(IWorkflowEnabled? document) =>
        new($"The approval settings for {document?.EntityType ?? "this document"} need correcting, so nothing was saved. Approval is switched on but no workflow is chosen.",
            TenantOf(document), document?.EntityType, false);

    public static WorkflowTriggerConditionException EmptyFields(IWorkflowEnabled document, IEnumerable<string> fields) =>
        new($"Whether {document.EntityType} needs approval depends on {string.Join(", ", fields)}, which is empty. Fill it in and try again.",
            TenantOf(document), document.EntityType, true);

    private static string? TenantOf(IWorkflowEnabled? document) => (document as AuditableEntity)?.TenantId;
}
