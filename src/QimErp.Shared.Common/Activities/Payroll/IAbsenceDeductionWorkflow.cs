using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Payroll;

[Workflow("AbsenceDeductionWorkflow")]
public interface IAbsenceDeductionWorkflow
{
    [WorkflowRun]
    Task RunAsync(AbsenceDeductionRequest request);
}
