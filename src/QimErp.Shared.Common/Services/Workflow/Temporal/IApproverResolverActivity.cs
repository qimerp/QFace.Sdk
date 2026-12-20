using Temporalio.Activities;

namespace QimErp.Shared.Common.Services.Workflow.Temporal;

/// <summary>Runs only on the qimerp-employee-approvals task queue (CoreHR Employee worker).</summary>
public interface IApproverResolverActivity
{
    [Activity]
    Task<List<ResolvedApprover>> ResolveApproversAsync(ApprovalWorkflowInput input, WorkflowStep step);

    /// <summary>Returns null when no Employee matches the email.</summary>
    [Activity]
    Task<ResolvedApprover?> ResolveInitiatorByEmailAsync(ResolveInitiatorRequest request);

    [Activity]
    Task<List<ResolvedApprover>> ResolveNotificationRecipientsAsync(
        ApprovalWorkflowInput input,
        WorkflowStep step,
        IReadOnlyList<string> recipientTokens);

    /// <summary>Returns null when no Employee matches the id.</summary>
    [Activity]
    Task<ResolvedApprover?> ResolveEmployeeByIdAsync(ResolveEmployeeByIdRequest request);
}

/// <summary>TenantId must stay a public property: the Temporal tenant-seeding interceptor reads it by reflection.</summary>
public record ResolveEmployeeByIdRequest(Guid EmployeeId, string TenantId);

/// <summary>TenantId must stay a public property: the Temporal tenant-seeding interceptor reads it by reflection.</summary>
public record ResolveInitiatorRequest(string Email, string TenantId);
