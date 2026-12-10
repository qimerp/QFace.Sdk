using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Temporalio.Common;
using Temporalio.Extensions.Hosting;
using Temporalio.Worker;
using QFace.Sdk.Temporal.Options;

namespace QFace.Sdk.Temporal.Extensions;

public static class TemporalWorkerServiceCollectionExtensions
{
    public static ITemporalWorkerServiceOptionsBuilder AddTemporalWorker(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var opts = ReadOptions(configuration);
        if (string.IsNullOrWhiteSpace(opts.TaskQueue))
            throw new InvalidOperationException(
                "Temporal:TaskQueue must be set in configuration when calling " +
                "AddTemporalWorker(configuration) without an explicit taskQueue parameter.");

        return services.BuildWorker(opts, opts.WithTaskQueueSuffix(opts.TaskQueue));
    }

    public static ITemporalWorkerServiceOptionsBuilder AddTemporalWorker(
        this IServiceCollection services,
        IConfiguration configuration,
        string taskQueue)
    {
        if (string.IsNullOrWhiteSpace(taskQueue))
            throw new ArgumentException("taskQueue must not be empty.", nameof(taskQueue));

        var opts = ReadOptions(configuration);
        return services.BuildWorker(opts, opts.WithTaskQueueSuffix(taskQueue));
    }

    public static ITemporalWorkerServiceOptionsBuilder AddTemporalWorker(
        this IServiceCollection services,
        Action<TemporalOptions> configure,
        string taskQueue)
    {
        if (string.IsNullOrWhiteSpace(taskQueue))
            throw new ArgumentException("taskQueue must not be empty.", nameof(taskQueue));

        var opts = new TemporalOptions();
        configure(opts);
        return services.BuildWorker(opts, opts.WithTaskQueueSuffix(taskQueue));
    }


    private static ITemporalWorkerServiceOptionsBuilder BuildWorker(
        this IServiceCollection services,
        TemporalOptions opts,
        string taskQueue)
    {
        // WorkerDeploymentOptions are required by Temporalio 1.11+ even when versioning is off.
        var buildId           = opts.BuildId ?? "unversioned";
        var deploymentVersion = new WorkerDeploymentVersion(taskQueue, buildId);
        var deploymentOptions = new WorkerDeploymentOptions(
            deploymentVersion,
            useWorkerVersioning: opts.UseWorkerVersioning);

        var builder = services.AddHostedTemporalWorker(taskQueue, deploymentOptions);

        builder.ConfigureOptions(workerOpts =>
        {
            if (opts.MaxConcurrentActivityExecutions.HasValue)
                workerOpts.MaxConcurrentActivities =
                    opts.MaxConcurrentActivityExecutions.Value;

            if (opts.MaxConcurrentWorkflowTaskExecutions.HasValue)
                workerOpts.MaxConcurrentWorkflowTasks =
                    opts.MaxConcurrentWorkflowTaskExecutions.Value;
        });

        builder.ConfigureOptions().Configure<IServiceScopeFactory>((workerOpts, scopes) =>
            workerOpts.Interceptors = [new Interceptors.TenantHeaderWorkerInterceptor(scopes)]);

        return builder;
    }

    private static TemporalOptions ReadOptions(IConfiguration configuration)
        => configuration
               .GetSection(TemporalOptions.SectionName)
               .Get<TemporalOptions>()
           ?? new TemporalOptions();
}
