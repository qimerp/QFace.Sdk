namespace QimErp.Shared.Common.Services.Workflow.Temporal;

public sealed record ModuleApprovalActivityRegistration(
    string[] EntityTypes,
    Type ActivityType);
