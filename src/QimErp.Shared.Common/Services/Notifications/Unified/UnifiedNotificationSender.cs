using Microsoft.Extensions.Options;
using QFace.Sdk.Temporal.Interceptors;
using QFace.Sdk.Temporal.Options;
using QimErp.Shared.Common.Services.MultiTenancy;
using Temporalio.Api.Enums.V1;
using Temporalio.Client;

namespace QimErp.Shared.Common.Services.Notifications.Unified;

public interface IUnifiedNotificationSender
{
    Task SendAsync(UnifiedNotificationRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Starts <see cref="IUnifiedNotificationWorkflow"/> with the current tenant in the Temporal tenant header, never in the payload.</summary>
public sealed class TemporalUnifiedNotificationSender(
    ITemporalClient client,
    IOptions<TemporalOptions> options,
    ITenantContext tenantContext) : IUnifiedNotificationSender
{
    public async Task SendAsync(UnifiedNotificationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.EventKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.OccurrenceId);

        var tenantId = tenantContext.TenantId;
        if (string.IsNullOrWhiteSpace(tenantId))
            throw new InvalidOperationException("A unified notification can only be sent inside a workspace.");
        if (client is not TemporalClient concrete)
            throw new InvalidOperationException("The Temporal client is unavailable.");

        var clientOptions = (TemporalClientOptions)concrete.Options.Clone();
        clientOptions.Interceptors = (clientOptions.Interceptors ?? [])
            .Append(new TenantHeaderClientInterceptor(tenantId, UnifiedNotificationConstants.WorkflowType)).ToArray();
        var tenantClient = new TemporalClient(concrete.Connection, clientOptions);

        await tenantClient.StartWorkflowAsync(
            (IUnifiedNotificationWorkflow workflow) => workflow.RunAsync(request),
            new WorkflowOptions(
                UnifiedNotificationConstants.WorkflowId(tenantId, request.EventKey, request.OccurrenceId),
                options.Value.WithTaskQueueSuffix(UnifiedNotificationConstants.TaskQueue))
            {
                IdConflictPolicy = WorkflowIdConflictPolicy.UseExisting,
                IdReusePolicy = WorkflowIdReusePolicy.AllowDuplicateFailedOnly,
                Rpc = new RpcOptions { CancellationToken = cancellationToken }
            });
    }
}
