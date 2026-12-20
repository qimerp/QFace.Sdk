using QimErp.Shared.Common.Services.Workflow;

namespace QimErp.Shared.Common.Extensions;

public static class WorkflowDefinitionProviderExtensions
{
    public static IServiceCollection AddWorkflowDefinitionProvider(this IServiceCollection services)
    {
        services.AddScoped<IWorkflowDefinitionCacheWriter, WorkflowDefinitionCacheWriter>();
        services.AddScoped<IWorkflowDefinitionProvider, WorkflowDefinitionProvider>();
        return services;
    }
}
