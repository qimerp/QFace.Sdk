using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Engagement;

public interface IEngagementSyncActivity
{
    [Activity] Task CreateRiskEmployeeQueryAsync(EngagementQuerySyncRequest request);
    [Activity] Task CreateHealthIssueEmployeeQueryAsync(EngagementQuerySyncRequest request);
    [Activity] Task CreateDisciplinaryCaseEmployeeQueryAsync(EngagementQuerySyncRequest request);
}
