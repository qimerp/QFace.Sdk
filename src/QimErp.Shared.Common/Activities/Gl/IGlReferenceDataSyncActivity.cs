using Temporalio.Activities;

namespace QimErp.Shared.Common.Activities.Gl;

public interface IGlReferenceDataSyncActivity
{
    [Activity]
    Task ProcessAsync(GlReferenceDataSyncRequest request, CancellationToken cancellationToken = default);
}
