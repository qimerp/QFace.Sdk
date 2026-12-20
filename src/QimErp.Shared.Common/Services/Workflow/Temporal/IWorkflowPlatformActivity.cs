using Temporalio.Activities;

namespace QimErp.Shared.Common.Services.Workflow.Temporal;

/// <summary>[Activity] attributes stay on this interface so callers can invoke it without referencing the concrete activity.</summary>
public interface IWorkflowPlatformActivity
{
    [Activity]
    Task<WorkflowInitResult> InitializeWorkflowRecordAsync(ApprovalWorkflowInput input);

    /// <summary>Without TenantId on the request the tenant-seeding interceptor skips seeding and this silently no-ops.</summary>
    [Activity]
    Task RecordStepApprovalAsync(RecordStepApprovalRequest request);

    [Activity]
    Task CompleteWorkflowRecordAsync(CompleteWorkflowRecordRequest request);

    [Activity]
    Task RecordRejectionAsync(RecordRejectionRequest request);

    [Activity]
    Task RecordReturnAsync(RecordReturnRequest request);

    [Activity]
    Task RecordTimeoutAsync(RecordTimeoutRequest request);
}

/// <summary>TenantId must stay a public property: the Temporal tenant-seeding interceptor reads it by reflection.</summary>
public record RecordStepApprovalRequest(
    Guid PlatformRecordId,
    WorkflowStep Step,
    ApprovalSignal Signal,
    bool IsLastStep,
    string? NextStepCode,
    string TenantId);

public record CompleteWorkflowRecordRequest(Guid PlatformRecordId, string TenantId);

public record RecordRejectionRequest(
    Guid PlatformRecordId,
    WorkflowStep Step,
    ApprovalSignal Signal,
    string TenantId);

public record RecordReturnRequest(
    Guid PlatformRecordId,
    WorkflowStep Step,
    ApprovalSignal Signal,
    string TenantId);

public record RecordTimeoutRequest(Guid PlatformRecordId, WorkflowStep Step, string TenantId);
