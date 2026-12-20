namespace QimErp.Shared.Common.Services.Workflow;

public enum WorkflowApprovalGateState
{
    /// <summary>Whether approval is needed could not be determined; refuse the write.</summary>
    Unavailable = 0,

    Off = 1,

    On = 2,
}
