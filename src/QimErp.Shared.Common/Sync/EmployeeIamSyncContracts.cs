namespace QimErp.Shared.Common.Sync;

public static class EmployeeIamSyncActivityNames
{
    public const string SyncAndProvision = "SyncAndProvisionEmployee:IAM";
}

/// <summary>Ids-only request for Platform IAM to pull the canonical CoreHr projection and sync/provision AspNetUsers.</summary>
public sealed record SyncAndProvisionEmployeeRequest
{
    public required string TenantId { get; init; }
    public required Guid EmployeeId { get; init; }
    public required Guid OperationId { get; init; }
    public long SourceVersion { get; init; }
    public bool GrantAccess { get; init; }
    public string? RequestedByUserId { get; init; }
    public IReadOnlyList<string>? RequestedRoleIds { get; init; }
    public string? GrantCompanyId { get; init; }
    public string? RevokeCompanyId { get; init; }
}

public static class EmployeeIamSyncStatuses
{
    public const string Provisioned = "Provisioned";
    public const string AwaitingAccess = "AwaitingAccess";
    public const string Conflict = "Conflict";
    public const string PendingApproval = "PendingApproval";
    public const string PendingDirectory = "PendingDirectory";
    public const string Skipped = "Skipped";
    public const string Failed = "Failed";
}

public sealed record EmployeeIamSyncResult
{
    public required string Status { get; init; }
    public Guid? UserId { get; init; }
    public string? ReasonCode { get; init; }
    public string? Message { get; init; }
    public long SyncedVersion { get; init; }

    public bool IsHealthy => Status is EmployeeIamSyncStatuses.Provisioned
        or EmployeeIamSyncStatuses.AwaitingAccess
        or EmployeeIamSyncStatuses.Conflict
        or EmployeeIamSyncStatuses.PendingApproval
        or EmployeeIamSyncStatuses.PendingDirectory
        or EmployeeIamSyncStatuses.Skipped;
}
