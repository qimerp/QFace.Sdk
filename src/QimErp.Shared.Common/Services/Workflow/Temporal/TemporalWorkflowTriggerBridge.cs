using QimErp.Shared.Common.Services.Workflow.Temporal.Approval;

namespace QimErp.Shared.Common.Services.Workflow.Temporal;

public sealed class TemporalWorkflowTriggerBridge(
    IApprovalWorkflowStarter starter,
    ILogger<TemporalWorkflowTriggerBridge> logger) : IWorkflowTriggerBridge
{
    public async Task<bool> TryTriggerTemporalWorkflowAsync(
        WorkflowEventMessage message,
        CancellationToken cancellationToken = default)
    {
        var input = ApprovalWorkflowInput.From(message);
        var result = await starter.StartAsync(input, cancellationToken);

        if (!result.Started && !result.AlreadyRunning)
        {
            logger.LogError(
                "Failed to start workflow. " +
                "EntityType={EntityType}, EntityId={EntityId}, Error={Error}.",
                message.EntityType, message.EntityId, result.ErrorMessage);

            return false;
        }

        logger.LogInformation(
            "Temporal workflow {Status}. " +
            "WorkflowId={WorkflowId}, EntityType={EntityType}, EntityId={EntityId}",
            result.AlreadyRunning ? "already running (skipped)" : "started",
            result.WorkflowId, message.EntityType, message.EntityId);

        return true;
    }
}
