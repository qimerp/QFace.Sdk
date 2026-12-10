using Temporalio.Workflows;

namespace QimErp.Shared.Common.Services.Workflow.Temporal;

/// <summary>Do not reference directly; use INotificationWorkflowStarter, which hides the task queue.</summary>
[Workflow]
public interface INotificationWorkflow
{
    [WorkflowRun]
    Task RunAsync(UnifiedMessageModel model);
}
