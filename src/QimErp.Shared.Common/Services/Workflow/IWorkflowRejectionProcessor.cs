namespace QimErp.Shared.Common.Services.Workflow;

public interface IWorkflowRejectionProcessor
{
    Task ProcessRejectionRequestAsync<TContext>(
        WorkflowRejectionRequestEvent @event,
        TContext context,
        CancellationToken cancellationToken = default)
        where TContext : DbContext;
}