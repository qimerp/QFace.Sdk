namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>The document's approval status does not allow the change. Retrying cannot succeed until the approval is decided.</summary>
public sealed class WorkflowDocumentLockedException : InvalidOperationException
{
    private WorkflowDocumentLockedException(IWorkflowEnabled document, string message) : base(message)
    {
        TenantId = (document as AuditableEntity)?.TenantId;
        EntityType = document.EntityType;
        Status = document.WorkflowStatus;
    }

    public string? TenantId { get; }
    public string EntityType { get; }
    public WorkflowStatus Status { get; }

    public static WorkflowDocumentLockedException ForEdit(IWorkflowEnabled document) =>
        new(document, document.WorkflowStatus == WorkflowStatus.InProgress
            ? "This record is waiting for approval. It can be changed once the approval is decided or withdrawn."
            : $"This record cannot be changed while its approval status is {document.WorkflowStatus}.");

    public static WorkflowDocumentLockedException ForDelete(IWorkflowEnabled document) =>
        new(document, $"This record cannot be deleted while its approval status is {document.WorkflowStatus}.");
}
