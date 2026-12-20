namespace QimErp.Shared.Common.Activities.Workflow;

public class WorkflowActorChangedEvent
{
    public WorkflowActorSourceType SourceType { get; set; }

    public Guid SourceId { get; set; }

    public string TenantId { get; set; } = string.Empty;

    /// <summary>Email of the actor. Required — used as a fallback lookup key in Workflow.</summary>
    public string Email { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? ProfilePictureUrl { get; set; }

    public Guid? ProfilePictureFileId { get; set; }

    public bool IsActive { get; set; } = true;

    public Guid? OrganizationalUnitId { get; set; }
    public string? OrganizationalUnitCode { get; set; }
    public string? OrganizationalUnitName { get; set; }

    /// <summary>SourceType of the supervisor — defaults to the same as <see cref="SourceType"/> when relevant.</summary>
    public WorkflowActorSourceType? SupervisorSourceType { get; set; }

    public Guid? SupervisorSourceId { get; set; }

    public string? SupervisorEmail { get; set; }
}
