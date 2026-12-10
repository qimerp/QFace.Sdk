namespace QimErp.Shared.Common.Workflow.Entities;

public class ResolvedApprover
{
    public Guid Id { get; set; }

    public string EmployeeCode { get; set; } = "";

    public string Name { get; set; } = "";

    public string Email { get; set; } = "";

    public string? ProfilePictureUrl { get; set; }

    public Guid? ProfilePictureFileId { get; set; }

    /// <summary>"role", "department", "direct_employee", "rank" or "ou".</summary>
    public string ApproverType { get; set; } = "";
}
