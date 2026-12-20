using Microsoft.Extensions.DependencyInjection.Extensions;
using QFace.Sdk.Temporal.Extensions;
using QimErp.Shared.Common.Services.Notifications;
using QimErp.Shared.Common.Services.Notifications.Unified;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.Services.Workflow.Temporal;
using QimErp.Shared.Common.Services.Workflow.Temporal.Approval;

namespace QimErp.Shared.Common.Extensions;

public static class TemporalServiceCollectionExtensions
{
    /// <summary>Registers the Temporal client and approval wrappers; every registration is TryAdd, so repeat calls are safe.</summary>
    public static IServiceCollection AddTemporalWorkflow(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var address = configuration["Temporal:Address"];
        if (string.IsNullOrWhiteSpace(address))
            return services; // Temporal not configured — skip entirely, actor fallback remains

        services.TryAddSingleton<QFace.Sdk.Temporal.Interceptors.IAmbientTenantAccessor, Services.MultiTenancy.TenantContext>();
        services.AddTemporalClient(configuration);

        services.TryAddSingleton<IApprovalWorkflowStarter,     ApprovalWorkflowStarter>();
        services.TryAddSingleton<IApprovalWorkflowSignaller,   ApprovalWorkflowSignaller>();
        services.TryAddSingleton<IApprovalWorkflowQueryClient, ApprovalWorkflowQueryClient>();
        services.TryAddSingleton<IApprovalWorkflowTerminator,  ApprovalWorkflowTerminator>();

        services.TryAddSingleton<IWorkflowTriggerBridge, TemporalWorkflowTriggerBridge>();

        services.TryAddSingleton<INotificationWorkflowStarter, NotificationWorkflowStarter>();
        services.TryAddScoped<IUnifiedNotificationSender, TemporalUnifiedNotificationSender>();

        return services;
    }

    public static IServiceCollection AddUnifiedNotifications(this IServiceCollection services)
    {
        services.TryAddScoped<IUnifiedNotificationSender, TemporalUnifiedNotificationSender>();
        return services;
    }

    /// <summary>Registers a module's approval activity (Scoped) for the given entity types; call once per module.</summary>
    public static IServiceCollection AddModuleApprovalActivity<TActivity>(
        this IServiceCollection services,
        params string[] entityTypes)
        where TActivity : class, IModuleApprovalActivity
    {
        services.AddScoped<TActivity>();

        services.AddSingleton<ModuleApprovalActivityRegistration>(
            _ => new ModuleApprovalActivityRegistration(entityTypes, typeof(TActivity)));

        return services;
    }
}
