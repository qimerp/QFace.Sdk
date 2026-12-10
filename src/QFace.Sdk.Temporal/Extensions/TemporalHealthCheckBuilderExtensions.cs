using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using QFace.Sdk.Temporal.HealthChecks;

namespace QFace.Sdk.Temporal.Extensions;

public static class TemporalHealthCheckBuilderExtensions
{
    /// <summary>Adds a liveness check tagged "live" and a Temporal connectivity check tagged "ready".</summary>
    public static IHealthChecksBuilder AddTemporalHealthChecks(this IHealthChecksBuilder builder)
    {
        builder.AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);
        return builder.AddTemporalHealthCheck();
    }

    public static IHealthChecksBuilder AddTemporalHealthCheck(
        this IHealthChecksBuilder builder,
        string name = "temporal",
        HealthStatus failureStatus = HealthStatus.Unhealthy,
        IEnumerable<string>? tags = null)
    {
        tags ??= ["ready"];

        builder.AddCheck<TemporalHealthCheck>(
            name,
            failureStatus,
            tags);

        return builder;
    }
}
