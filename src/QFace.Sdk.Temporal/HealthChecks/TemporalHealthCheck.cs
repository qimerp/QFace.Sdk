using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Temporalio.Client;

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
            await client.Connection.WorkflowService.GetSystemInfoAsync(
                new Temporalio.Api.WorkflowService.V1.GetSystemInfoRequest(),
                new RpcOptions { CancellationToken = cancellationToken });

            return HealthCheckResult.Healthy("Temporal connection is healthy.");
        }
        catch (OperationCanceledException)
        {
            return HealthCheckResult.Degraded("Temporal health check timed out.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Temporal connection check failed.");
            return HealthCheckResult.Unhealthy(
                $"Temporal connection failed: {ex.Message}", ex);
        }
    }
}
