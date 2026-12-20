namespace QimErp.Shared.Common.Workflow.Definitions;

/// <summary>Department names must match tenant organizational units.</summary>
public static class EmployeeCreateApprovalWorkflowDefinition
{
    public const string WorkflowCode = "employee-create-approval";

    public const string HrDepartmentName = "Human Resources";

    public const string ItDepartmentName = "Information Technology";

    /// <summary>Without a bypass role a new tenant with no HR employees can never approve its first hire.</summary>
    private static readonly List<string> DefaultBypassRoles = ["SUPER_ADMIN"];

    public const string SalonHrDepartmentName = SalonBeautyDepartmentNames.Hr;

    public const string SalonItDepartmentName = SalonBeautyDepartmentNames.Operations;

    public static class SalonBeautyDepartmentNames
    {
        public const string Hr = "Salon Administration";
        public const string Operations = "Salon Operations";
    }

    public static WorkflowDefinition Create() =>
        Create(HrDepartmentName, ItDepartmentName);

    public static WorkflowDefinition CreateForSalonBeauty() =>
        Create(SalonHrDepartmentName, SalonItDepartmentName);

    public static WorkflowDefinition Create(string hrDepartmentName, string? itDepartmentName = null)
    {
        var hr = string.IsNullOrWhiteSpace(hrDepartmentName) ? HrDepartmentName : hrDepartmentName.Trim();
        var it = string.IsNullOrWhiteSpace(itDepartmentName) ? ItDepartmentName : itDepartmentName.Trim();

        return new WorkflowDefinition
        {
            Steps =
            [
                new WorkflowStep
                {
                    StepCode = "HR_REVIEW",
                    Name = "HR Review",
                    Description = "HR team reviews new employee details and supporting documents",
                    Order = 1,
                    RequiredApprovers = [Dept(hr)],
                    RequiredApprovals = 1,
                    TimeoutDays = 3,
                    BypassRoles = [.. DefaultBypassRoles],
                    OnApproval = new WorkflowStepAction { NextStepCode = "DEPT_HEAD_APPROVAL" },
                    OnRejection = new WorkflowStepAction { NextStepCode = "complete", CompleteWorkflow = true }
                },
                new WorkflowStep
                {
                    StepCode = "DEPT_HEAD_APPROVAL",
                    Name = "Department Head Approval",
                    Description = "Hiring manager / department head approves the hire",
                    Order = 2,
                    RequiredApprovers = [DirectManager()],
                    RequiredApprovals = 1,
                    TimeoutDays = 5,
                    BypassRoles = [.. DefaultBypassRoles],
                    OnApproval = new WorkflowStepAction { NextStepCode = "IT_SETUP" },
                    OnRejection = new WorkflowStepAction { NextStepCode = "complete", CompleteWorkflow = true }
                },
                new WorkflowStep
                {
                    StepCode = "IT_SETUP",
                    Name = "IT Setup",
                    Description = "IT provisions accounts, equipment and system access",
                    Order = 3,
                    RequiredApprovers = [Dept(it)],
                    RequiredApprovals = 1,
                    TimeoutDays = 2,
                    BypassRoles = [.. DefaultBypassRoles],
                    OnApproval = new WorkflowStepAction { NextStepCode = "FINAL_VERIFICATION" }
                },
                new WorkflowStep
                {
                    StepCode = "FINAL_VERIFICATION",
                    Name = "Final HR Verification",
                    Description = "HR completes final checks before activation and onboarding",
                    Order = 4,
                    RequiredApprovers = [Dept(hr)],
                    RequiredApprovals = 1,
                    TimeoutDays = 2,
                    BypassRoles = [.. DefaultBypassRoles],
                    OnApproval = new WorkflowStepAction { NextStepCode = "complete", CompleteWorkflow = true }
                }
            ],
            Notifications = new WorkflowNotificationSettings { SendEmailNotifications = true },
            Timeout = new WorkflowTimeoutSettings { DefaultTimeoutDays = 5 }
        };
    }

    public static WorkflowDefinition Resolve(string? variant = null, string? hrDepartment = null, string? itDepartment = null) =>
        variant?.Trim().ToLowerInvariant() switch
        {
            "salon" or "salon-beauty" or "beauty" => CreateForSalonBeauty(),
            _ when !string.IsNullOrWhiteSpace(hrDepartment) => Create(hrDepartment, itDepartment),
            _ => Create()
        };

    private static WorkflowApprover Dept(string name) =>
        new() { Type = "department", ValueId = "", Value = name };

    private static WorkflowApprover DirectManager() =>
        new() { Type = "direct_manager", ValueId = "", Value = "Hiring Manager" };
}
