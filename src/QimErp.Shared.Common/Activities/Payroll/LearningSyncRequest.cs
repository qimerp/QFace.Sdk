namespace QimErp.Shared.Common.Activities.Payroll;

public class LearningSyncRequest
{
    /// <summary>EnrollmentCompleted | CertificateIssued.</summary>
    public string Action { get; set; } = "";

    public string TenantId { get; set; } = "";
    public string TriggeredBy { get; set; } = "";

    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";

    public Guid EnrollmentId { get; set; }
    public decimal? Score { get; set; }
    public string? Grade { get; set; }
    public DateTime CompletedAt { get; set; }

    public Guid? CertificateId { get; set; }
    public string? CourseTitle { get; set; }
    public DateTime IssuedAt { get; set; }
}
