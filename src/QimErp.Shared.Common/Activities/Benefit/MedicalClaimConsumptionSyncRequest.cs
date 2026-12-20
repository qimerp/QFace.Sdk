namespace QimErp.Shared.Common.Activities.Benefit;

public class MedicalClaimConsumptionSyncRequest
{
    public string Action { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string? CompanyId { get; set; }
    public string? TriggeredBy { get; set; }

    public Guid EmployeeId { get; set; }
    public DateOnly ClaimDate { get; set; }
    public decimal ApprovedAmount { get; set; }
    public string? CurrencyCode { get; set; }

    public string SourceModule { get; set; } = string.Empty;
    public Guid SourceClaimId { get; set; }
    public string? SourceClaimCode { get; set; }

    public string? ReversalReason { get; set; }
}

public static class MedicalClaimConsumptionSyncActions
{
    public const string ClaimApproved = "MedicalClaimApproved";
    public const string ClaimReversed = "MedicalClaimReversed";
}
