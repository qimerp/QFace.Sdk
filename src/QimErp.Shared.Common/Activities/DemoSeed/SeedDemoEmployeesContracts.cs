using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.DemoSeed;

[Workflow("SeedDemoEmployeesWorkflow")]
public interface ISeedDemoEmployeesWorkflow
{
    [WorkflowRun]
    Task<SeedDemoEmployeesResult> RunAsync(SeedDemoEmployeesRequest request);

    [WorkflowQuery]
    SeedProgress GetProgress();
}

public sealed class SeedDemoEmployeesRequest
{
    public required string TenantId { get; set; }
    public required string Domain { get; set; }
    public required int Count { get; set; }
    public required string IndustryCode { get; set; }
    public required string CompanyTypeCode { get; set; }
    public string CountryCode { get; set; } = "GH";
    public Guid? SuperAdminEmployeeId { get; set; }
    public bool DryRun { get; set; }
    public int? RandomSeed { get; set; }
    public required string SystemUserId { get; set; }
    public required string SystemUserEmail { get; set; }
    public required string SystemUserName { get; set; }
    public required string WorkEmailDomain { get; set; }
    public string? ParentWorkflowId { get; set; }

    /// <summary>Null makes seeded descriptions fall back to "the company".</summary>
    public string? CompanyName { get; set; }
}

public sealed class SeedDemoEmployeesResult
{
    public bool Success { get; set; }
    public int OrgUnitsCreated { get; set; }
    public int JobTitlesCreated { get; set; }
    public int StationsCreated { get; set; }
    public int EmployeesCreated { get; set; }
    public int EmployeesFailed { get; set; }
    public int SupervisorsAssigned { get; set; }
    public List<string> Errors { get; } = new();
    public TimeSpan Elapsed { get; set; }
}

public sealed class SeedProgress
{
    public string Phase { get; set; } = "Pending"; // Pending | OrgScaffolding | Employees | Supervisors | Done
    public string? SubPhase { get; set; }           // e.g. "Importing employees (1/2)" | "Seeding profiles (2/2)"
    public int Total { get; set; }
    public int Completed { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public string? CurrentBatchInfo { get; set; }
}
