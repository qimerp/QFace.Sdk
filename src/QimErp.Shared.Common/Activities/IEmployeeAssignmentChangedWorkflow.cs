using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities;

[Workflow("EmployeeAssignmentChangedWorkflow")]
public interface IEmployeeAssignmentChangedWorkflow
{
    [WorkflowRun]
    Task RunAsync(EmployeeAssignmentChangedRequest request);
}
