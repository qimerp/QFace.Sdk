namespace QimErp.Shared.Common.Activities.Leave;

public class EmployeePerformanceRatingSyncRequest
{
    public string TenantId { get; set; } = "";
    public string CompanyId { get; set; } = "";
    public string TriggeredBy { get; set; } = "";

    public Guid EmployeeId { get; set; }
    public Guid ReviewId { get; set; }
    public string ReviewCode { get; set; } = "";
    public decimal OverallRating { get; set; }
    public DateTime RatedAtUtc { get; set; }
}
