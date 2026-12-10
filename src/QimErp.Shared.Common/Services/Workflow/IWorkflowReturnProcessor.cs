namespace QimErp.Shared.Common.Services.Workflow;

public interface IWorkflowReturnProcessor
{
    Task ProcessReturnRequestAsync<TContext>(
        WorkflowReturnRequestEvent @event,
        TContext context,
        CancellationToken cancellationToken = default)
        where TContext : DbContext;
}
