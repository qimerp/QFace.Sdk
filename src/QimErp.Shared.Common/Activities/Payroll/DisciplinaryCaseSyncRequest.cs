namespace QimErp.Shared.Common.Activities.Payroll;

public class DisciplinaryCaseSyncRequest
{
    /// <summary>Interdicted | Exonerated | BonusWithheld | BonusReleased.</summary>
    public string Action { get; set; } = "";

    public string TenantId { get; set; } = "";
    public string TriggeredBy { get; set; } = "";

    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";

    public string CaseCode { get; set; } = "";
    public string? Reason { get; set; }

    public DateTime InterdictionStartDate { get; set; }

    public DateTime ExonerationDate { get; set; }

    public DateTime ActionDate { get; set; }
    public decimal? BonusAmount { get; set; }
    public DateTime ReleaseDate { get; set; }
}
