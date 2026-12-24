using System.Collections.Frozen;

namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Set-up and announcements that may belong to every company in the group, so their approval may have no company; never a record about a person, their pay or a transaction. Pairs are case-sensitive and must equal the module and entity type sent with the approval.</summary>
public static class WorkflowCompanyOptionalTypes
{
    public static IReadOnlySet<(string Module, string EntityType)> All { get; } = new[]
    {
        ("HR", "Rank"),
        ("HR", "OrganizationalUnit"),
        ("HR", "Station"),
        ("HR", "CompanyNews"),
        ("HR", "JobStatus"),
        ("HR", "JobTitle"),
        ("HR", "OnboardingTemplate"),
        ("HR", "OffboardingTemplate"),
        ("Leave", "Holiday"),
        ("Leave", "LeaveType"),
        ("Payroll", "Grade"),
        ("Payroll", "GradeSalaryStep"),
        ("Payroll", "PayrollGroup"),
        ("Performance", "AppraisalPeriod"),
        ("Surveys", "Template"),
        ("Benefit", "BenefitPlan"),
        ("Learning", "Course"),
    }.ToFrozenSet();

    public static bool Contains(string? module, string? entityType) =>
        module is not null && entityType is not null && All.Contains((module, entityType));
}
