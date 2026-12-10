namespace QimErp.Shared.Common.Services.Workflow.Temporal;

public class ApprovalSignal
{
    public bool IsApproved { get; set; }
    public string StepCode { get; set; } = "";
    public string ApprovedBy { get; set; } = "";
    public string? ApprovedByName { get; set; }
    /// <summary>CoreHr Employee id (ICurrentUserService.GetEmployeeId()), never the IAM user id from GetUserId().</summary>
    public string? ApprovedById { get; set; }
    public string? ApprovedByImage { get; set; }
    public string Comments { get; set; } = "";
    public DateTime ActedAt { get; set; } = DateTime.UtcNow;
    public string? OnBehalfOfEmployeeId { get; set; }
    public string? OnBehalfOfName { get; set; }
}
