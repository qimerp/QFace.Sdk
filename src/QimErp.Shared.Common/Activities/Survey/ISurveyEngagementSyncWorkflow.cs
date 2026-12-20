namespace QimErp.Shared.Common.Activities.Survey;

public interface ISurveyEngagementSyncWorkflow
{
    Task RunAsync(SurveyEngagementSyncRequest request);
}
