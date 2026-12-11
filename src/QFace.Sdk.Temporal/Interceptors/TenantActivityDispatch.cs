using System.Linq.Expressions;
using System.Text.Json;
using Temporalio.Activities;
using Temporalio.Api.Enums.V1;
using Temporalio.Client;
using Temporalio.Common;
using Temporalio.Exceptions;
using Temporalio.Extensions.Hosting;
using Temporalio.Workflows;

namespace QFace.Sdk.Temporal.Interceptors;

public sealed record TenantActivityRun(
    string TenantId,
    string WorkflowId,
    string Activity,
    string TaskQueue,
    IReadOnlyList<object?> Arguments,
    TimeSpan StartToCloseTimeout,
    TimeSpan? HeartbeatTimeout,
    RetryPolicy? RetryPolicy,
    TimeSpan Timeout);

[Workflow(WorkflowType)]
public sealed class TenantActivityWorkflow
{
    public const string WorkflowType = "QimErpTenantActivityWorkflow";

    [WorkflowRun]
    public Task<JsonElement?> RunAsync(TenantActivityRun run) =>
        Workflow.ExecuteActivityAsync<JsonElement?>(run.Activity, run.Arguments, new ActivityOptions
        {
            TaskQueue = run.TaskQueue,
            StartToCloseTimeout = run.StartToCloseTimeout,
            HeartbeatTimeout = run.HeartbeatTimeout,
            RetryPolicy = run.RetryPolicy,
        });
}

public class TenantActivityDispatchActivities(ITemporalClient temporal)
{
    public const string ActivityName = "RunTenantActivity";
    public const string FailedErrorType = "TenantActivityFailed";

    private static readonly TimeSpan HeartbeatPeriod = TimeSpan.FromSeconds(30);

    /// <summary>Cross-tenant on purpose: sweeps call it without a tenant header, and it runs the tenant's activity under that tenant's header.</summary>
    [CrossTenantActivity]
    [Activity(ActivityName)]
    public async Task<JsonElement?> RunAsync(TenantActivityRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (string.IsNullOrWhiteSpace(run.TenantId) || string.IsNullOrWhiteSpace(run.WorkflowId)
            || string.IsNullOrWhiteSpace(run.Activity) || string.IsNullOrWhiteSpace(run.TaskQueue))
            throw new ApplicationFailureException("A tenant activity run needs a tenant, workflow id, activity and task queue.",
                errorType: FailedErrorType, nonRetryable: true);

        var execution = ActivityExecutionContext.HasCurrent ? ActivityExecutionContext.Current : null;
        var cancellationToken = execution?.CancellationToken ?? CancellationToken.None;
        WorkflowHandle<TenantActivityWorkflow, JsonElement?> handle;
        using (TemporalTenantScope.Begin(run.TenantId))
        {
            try
            {
                handle = await temporal.StartWorkflowAsync((TenantActivityWorkflow wf) => wf.RunAsync(run),
                    new WorkflowOptions(run.WorkflowId, run.TaskQueue)
                    {
                        IdConflictPolicy = WorkflowIdConflictPolicy.UseExisting,
                        IdReusePolicy = WorkflowIdReusePolicy.AllowDuplicateFailedOnly,
                        ExecutionTimeout = run.Timeout,
                        Rpc = new RpcOptions { CancellationToken = cancellationToken },
                    });
            }
            catch (WorkflowAlreadyStartedException)
            {
                handle = temporal.GetWorkflowHandle<TenantActivityWorkflow, JsonElement?>(run.WorkflowId);
            }
        }

        try
        {
            var result = handle.GetResultAsync(rpcOptions: new RpcOptions { CancellationToken = cancellationToken });
            if (execution is not null)
            {
                using var timer = new PeriodicTimer(HeartbeatPeriod);
                while (await Task.WhenAny(result, timer.WaitForNextTickAsync(cancellationToken).AsTask()) != result)
                    execution.Heartbeat();
            }
            return await result;
        }
        catch (WorkflowFailedException ex)
        {
            var cause = ApplicationCause(ex);
            throw new ApplicationFailureException(cause?.Message ?? ex.Message,
                errorType: cause?.ErrorType ?? FailedErrorType, nonRetryable: true);
        }
    }

    private static ApplicationFailureException? ApplicationCause(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is ApplicationFailureException application)
                return application;
        }
        return null;
    }
}

/// <summary>Runs a tenant's activity from a cross-tenant sweep; the sweep's worker must register <see cref="TenantActivityDispatch.AddTenantActivityDispatch"/>.</summary>
public static class TenantActivityDispatch
{
    private static readonly TimeSpan DispatchMargin = TimeSpan.FromMinutes(1);

    /// <param name="timeout">How long the tenant activity may run, retries included.</param>
    public static Task<TResult> ExecuteAsync<TActivities, TResult>(
        string tenantId, Expression<Func<TActivities, Task<TResult>>> activity, ActivityOptions options, TimeSpan timeout) =>
        Workflow.ExecuteActivityAsync<TResult>(TenantActivityDispatchActivities.ActivityName,
            [Run(tenantId, activity.Body, options, timeout)], DispatchOptions(timeout));

    /// <param name="timeout">How long the tenant activity may run, retries included.</param>
    public static Task ExecuteAsync<TActivities>(
        string tenantId, Expression<Func<TActivities, Task>> activity, ActivityOptions options, TimeSpan timeout) =>
        Workflow.ExecuteActivityAsync(TenantActivityDispatchActivities.ActivityName,
            [Run(tenantId, activity.Body, options, timeout)], DispatchOptions(timeout));

    public static ITemporalWorkerServiceOptionsBuilder AddTenantActivityDispatch(this ITemporalWorkerServiceOptionsBuilder builder) =>
        builder.AddWorkflow<TenantActivityWorkflow>().AddScopedActivities<TenantActivityDispatchActivities>();

    private static TenantActivityRun Run(string tenantId, Expression body, ActivityOptions options, TimeSpan timeout)
    {
        if (body is not MethodCallExpression call)
            throw new ArgumentException("A tenant activity must be a single activity method call.", nameof(body));

        var activity = ActivityDefinition.Create(call.Method, _ => null).Name;
        var arguments = call.Arguments
            .Select(argument => Expression.Lambda(argument).Compile().DynamicInvoke())
            .ToList();
        return new TenantActivityRun(
            tenantId,
            $"{Workflow.Info.WorkflowId}-{tenantId}-{activity}-{Workflow.NewGuid():N}",
            activity,
            options.TaskQueue ?? Workflow.Info.TaskQueue,
            arguments,
            options.StartToCloseTimeout ?? timeout,
            options.HeartbeatTimeout,
            options.RetryPolicy,
            timeout);
    }

    private static ActivityOptions DispatchOptions(TimeSpan timeout) => new()
    {
        StartToCloseTimeout = timeout + DispatchMargin,
        HeartbeatTimeout = TimeSpan.FromMinutes(2),
        RetryPolicy = new RetryPolicy { MaximumAttempts = 3, InitialInterval = TimeSpan.FromSeconds(10) },
    };
}
