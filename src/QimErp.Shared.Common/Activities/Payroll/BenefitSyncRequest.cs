namespace QimErp.Shared.Common.Activities.Payroll;

public class BenefitSyncRequest
{
    /// <summary>EnrollmentCreated | EnrollmentUpdated | EnrollmentTerminated | LoanCreated | LoanRepayment | LoanApproved | LoanStopped | AccommodationAllocated | AccommodationVacated.</summary>
    public string Action { get; set; } = "";

    public string TenantId { get; set; } = "";
    public string? CompanyId { get; set; }
    public string TriggeredBy { get; set; } = "";

    public long? SourceVersion { get; set; }
    public bool? IsTaxable { get; set; }
    public Guid? SourceEnrollmentId { get; set; }
    public Guid? SourceAccommodationId { get; set; }

    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";

    public string? EnrollmentCode { get; set; }
    public string? BenefitPlanName { get; set; }
    public decimal MonthlyPremium { get; set; }
    public DateTime EffectiveDate { get; set; }
    public DateTime? TerminationDate { get; set; }

    public string? LoanCode { get; set; }
    public decimal PaymentAmount { get; set; }
    public decimal OutstandingBalance { get; set; }
    public Guid? LoanId { get; set; }
    public decimal InstallmentAmount { get; set; }
    public int InstallmentCount { get; set; }

    /// <summary>The last instalment carries the rounding; null means every instalment equals <see cref="InstallmentAmount"/>.</summary>
    public decimal? FinalInstallmentAmount { get; set; }

    public DateOnly? FirstDeductionOn { get; set; }
    public string? CurrencyCode { get; set; }

    /// <summary>Cancelled | Defaulted | Settled. Set on LoanStopped.</summary>
    public string? StopKind { get; set; }

    /// <summary>Set on LoanRepayment; Payroll applies each id once. Null on payloads that predate it.</summary>
    public Guid? RepaymentId { get; set; }

    public string? AccommodationCode { get; set; }
    public decimal MonthlyRent { get; set; }
    public DateTime AllocationDate { get; set; }
    public DateTime? TenancyAgreementEndDate { get; set; }
    public DateTime? VacateDate { get; set; }
}
