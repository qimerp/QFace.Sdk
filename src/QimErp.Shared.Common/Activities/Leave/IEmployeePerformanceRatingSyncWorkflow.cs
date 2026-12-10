using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Leave;

[Workflow("EmployeePerformanceRatingSyncWorkflow")]
public interface IEmployeePerformanceRatingSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(EmployeePerformanceRatingSyncRequest request);
}
