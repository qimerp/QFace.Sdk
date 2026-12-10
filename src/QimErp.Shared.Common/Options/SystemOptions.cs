namespace QimErp.Shared.Common.Options;

public class SystemOptions
{
    public const string SectionName = "System";
    public string DefaultUserId { get; set; } = "system";
    public string DefaultUserName { get; set; } = "System";
    public string DefaultSystemEmail { get; set; } = "system@qimerp.com";
    public string ConsumerSystemEmail { get; set; } = "system@consumer";
    public string DefaultNextStepName { get; set; } = "Final Review";
    public string DefaultRequesterName { get; set; } = "Requester";
    public string DefaultApproverName { get; set; } = "Approver";
    public string DefaultWorkflowCodeDisplayName { get; set; } = "Workflow Request";

    /// <summary>When true, Temporal NotificationActivity owns step emails and the legacy processor skips them.</summary>
    public bool TemporalOwnsWorkflowNotifications { get; set; } = true;

    public CompanyOptions Company { get; set; } = new();
}

public class CompanyOptions
{
    /// <summary>Kill switch: when true every request resolves to <c>CompanyScope.Inactive</c> regardless of claims or headers.</summary>
    public bool ForceInactive { get; set; }
}
