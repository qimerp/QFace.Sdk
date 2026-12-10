using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.TenantOnboarding;

[Workflow("TenantOnboardingWorkflow")]
public interface ITenantOnboardingWorkflow
{
    [WorkflowRun]
    Task RunAsync(TenantOnboardingStartRequest request);
}
