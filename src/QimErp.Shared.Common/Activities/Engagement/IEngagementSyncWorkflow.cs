namespace QimErp.Shared.Common.Activities.Engagement;

public interface IEngagementSyncWorkflow
{
    Task ProcessRiskAsync(EngagementQuerySyncRequest request);
    Task ProcessHealthIssueAsync(EngagementQuerySyncRequest request);
    Task ProcessDisciplinaryCaseAsync(EngagementQuerySyncRequest request);
}
