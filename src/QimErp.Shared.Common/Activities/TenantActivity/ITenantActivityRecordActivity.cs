using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.TenantActivity;

public interface ITenantActivityRecordActivity
{
    // No CancellationToken parameter: Temporal cannot serialize it and every attempt fails. Use ActivityExecutionContext.Current.CancellationToken.
    [Activity("RecordTenantActivity:IAM")]
    Task RecordAsync(RecordTenantActivityRequest request);
}
