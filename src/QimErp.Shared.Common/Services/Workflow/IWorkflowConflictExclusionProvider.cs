namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Implement when specific employees (e.g. subject or accused) must be excluded from approving the row.</summary>
public interface IWorkflowConflictExclusionProvider
{
    IReadOnlyCollection<Guid> GetExcludedApproverEmployeeIds();
}
