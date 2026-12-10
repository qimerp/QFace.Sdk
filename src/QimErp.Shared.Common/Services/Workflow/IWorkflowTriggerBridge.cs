namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Returning true suppresses the interceptor's own approval-required publish.</summary>
public interface IWorkflowTriggerBridge
{
    Task<bool> TryTriggerTemporalWorkflowAsync(WorkflowEventMessage message, CancellationToken cancellationToken = default);
}
