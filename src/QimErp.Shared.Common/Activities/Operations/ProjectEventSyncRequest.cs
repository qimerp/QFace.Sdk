using QimErp.Shared.Common.Events;

namespace QimErp.Shared.Common.Activities.Operations;

public enum ProjectEventOperation
{
    Created,
    Updated,
    Deleted
}

public class ProjectEventSyncRequest
{
    public ProjectEventOperation Operation { get; set; }
    public string TenantId { get; set; } = string.Empty;

    public ProjectCreatedEvent? Created { get; set; }
    public ProjectUpdatedEvent? Updated { get; set; }
    public ProjectDeletedEvent? Deleted { get; set; }
}
