using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Payroll;

[Workflow("AbsenceDeductionWriteBackWorkflow")]
public interface IAbsenceDeductionWriteBackWorkflow
{
    [WorkflowRun]
    Task RunAsync(AbsenceDeductionWriteBackRequest request);
}
