namespace QimErp.Shared.Common.Activities.Payroll;

public class AbsenceDeductionWriteBackRequest
{
    public string TenantId { get; set; } = "";
    public string CompanyId { get; set; } = "";
    public string TriggeredBy { get; set; } = "";

    public Guid AbsenceId { get; set; }
    public Guid DeductionAdjustmentId { get; set; }
}
