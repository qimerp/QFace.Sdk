namespace QimErp.Shared.Common.Workflow.Contracts;

public interface IWorkflowAwareContext
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
