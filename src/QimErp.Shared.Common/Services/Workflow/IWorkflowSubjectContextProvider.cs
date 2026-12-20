namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Implement when approver resolution should target a related entity (e.g. parent employee) instead of the row itself.</summary>
public interface IWorkflowSubjectContextProvider
{
    string? GetWorkflowSubjectContextType();
    string? GetWorkflowSubjectContextId();
}
