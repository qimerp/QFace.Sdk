using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Survey;

public interface ISurveyEngagementSyncActivity
{
    [Activity] Task SyncSurveyAsync(SurveyEngagementSyncRequest request);
}
