namespace QimErp.Shared.Common.Services.Workflow;

public interface IWorkflowModuleApprovalGate
{
    /// <summary>Returns false only when the Workflow module is known to be absent; an unreadable module state returns true.</summary>
    Task<bool> IsApprovalModuleEnabledAsync(string? tenantId, CancellationToken cancellationToken = default);

    /// <summary>On Unavailable throw WorkflowApprovalStateUnavailableException, never save unapproved; on CREATE a preset WorkflowCode that differs from the config throws WorkflowPresetCodeMismatchException.</summary>
    async Task<WorkflowApprovalGateState> GetApprovalStateAsync(
        string? tenantId,
        string? module,
        string entityType,
        string operation,
        string? workflowCode = null,
        IWorkflowEnabled? entity = null,
        CancellationToken cancellationToken = default) =>
        await IsApprovalModuleEnabledAsync(tenantId, cancellationToken)
            ? WorkflowApprovalGateState.On
            : WorkflowApprovalGateState.Unavailable;
}
