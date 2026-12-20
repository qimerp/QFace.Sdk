using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

[Workflow("CustomerSyncWorkflow")]
public interface ICustomerSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(CustomerSyncRequest request);
}
