using Microsoft.Extensions.Logging;
using Temporalio.Client;
using Temporalio.Exceptions;
using QFace.Sdk.Temporal.Abstractions;

namespace QFace.Sdk.Temporal.Implementations;

internal sealed class WorkflowTerminator(
    ITemporalClient client,
    ILogger<WorkflowTerminator> logger) : IWorkflowTerminator
{
    public async Task<WorkflowTerminationResult> CancelAsync(
        string workflowId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var handle = client.GetWorkflowHandle(workflowId);
            await handle.CancelAsync();

            logger.LogInformation(
                "Cancellation requested. WorkflowId={WorkflowId}, Reason={Reason}",
                workflowId, reason);

            return new WorkflowTerminationResult { Success = true };
        }
        catch (RpcException ex) when (ex.Code == RpcException.StatusCode.NotFound)
        {
            logger.LogWarning(
                "Workflow not found for cancel. WorkflowId={WorkflowId}",
                workflowId);

            return new WorkflowTerminationResult { Success = true, AlreadyGone = true };
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Cancel failed. WorkflowId={WorkflowId}", workflowId);

            return new WorkflowTerminationResult
            {
                Success      = false,
                ErrorMessage = "The workflow could not be cancelled."
            };
        }
    }

    public async Task<WorkflowTerminationResult> TerminateAsync(
        string workflowId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var handle = client.GetWorkflowHandle(workflowId);
            await handle.TerminateAsync(reason);

            logger.LogWarning(
                "Workflow TERMINATED. WorkflowId={WorkflowId}, Reason={Reason}",
                workflowId, reason);

            return new WorkflowTerminationResult { Success = true };
        }
        catch (RpcException ex) when (ex.Code == RpcException.StatusCode.NotFound)
        {
            logger.LogWarning(
                "Workflow not found for terminate. WorkflowId={WorkflowId}",
                workflowId);

            return new WorkflowTerminationResult { Success = true, AlreadyGone = true };
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Terminate failed. WorkflowId={WorkflowId}", workflowId);

            return new WorkflowTerminationResult
            {
                Success      = false,
                ErrorMessage = "The workflow could not be terminated."
            };
        }
    }
}
