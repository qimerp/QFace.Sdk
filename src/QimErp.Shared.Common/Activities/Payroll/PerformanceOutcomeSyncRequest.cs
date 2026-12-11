namespace QimErp.Shared.Common.Activities.Payroll;

public class PerformanceOutcomeSyncRequest
{
    public string TenantId { get; set; } = "";
    public string TriggeredBy { get; set; } = "";

    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";

    public Guid OutcomeId { get; set; }
    public string OutcomeCode { get; set; } = "";
    public decimal? BonusAmount { get; set; }
    public string? CurrencyCode { get; set; }
    public string ReviewCode { get; set; } = "";
}
