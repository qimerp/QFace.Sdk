using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Temporalio.Api.WorkflowService.V1;
using Temporalio.Client;
using Temporalio.Exceptions;

namespace QFace.Sdk.Temporal.HealthChecks;

public sealed class TemporalHealthCheck(
    ITemporalClient client,
    ILogger<TemporalHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            try
            {
                await ProbeAsync(cancellationToken);
            }
            catch (RpcException ex) when (!cancellationToken.IsCancellationRequested &&
                ex.Code is RpcException.StatusCode.Cancelled or RpcException.StatusCode.Unavailable)
            {
                logger.LogWarning("Retrying Temporal health check after {Code}.", ex.Code);
                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
                await ProbeAsync(cancellationToken);
            }

            return HealthCheckResult.Healthy("Temporal connection is healthy.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Degraded("Temporal health check timed out.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogError("Temporal connection check failed with {Error}.",
                ex is RpcException rpc ? rpc.Code.ToString() : ex.GetType().Name);
            return HealthCheckResult.Unhealthy("Temporal connection failed.");
        }
    }

    private Task ProbeAsync(CancellationToken cancellationToken) =>
        client.Connection.WorkflowService.GetSystemInfoAsync(
            new GetSystemInfoRequest(),
            new RpcOptions
            {
                Retry = false,
                Timeout = TimeSpan.FromSeconds(2),
                CancellationToken = cancellationToken
            });
}
