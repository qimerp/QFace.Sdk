namespace QimErp.Shared.Common.Activities.People;

public class EmployeePromotionSyncRequest
{
    public string TenantId { get; set; } = "";
    public string TriggeredBy { get; set; } = "";

    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";

    public Guid OutcomeId { get; set; }
    public string OutcomeCode { get; set; } = "";
    public decimal? NewSalaryAmount { get; set; }
    public string? NewGradeCode { get; set; }
    public string? PromotionNewRole { get; set; }
    public string ReviewCode { get; set; } = "";
}
