using System.Collections;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Temporalio.Activities;
using Temporalio.Api.Common.V1;
using Temporalio.Client;
using Temporalio.Client.Interceptors;
using Temporalio.Client.Schedules;
using Temporalio.Converters;
using Temporalio.Exceptions;
using Temporalio.Worker.Interceptors;
using Temporalio.Workflows;

namespace QFace.Sdk.Temporal.Interceptors;

/// <summary>Sets the tenant header on starts of one workflow type to a fixed tenant.</summary>
public sealed class TenantHeaderClientInterceptor(string tenantId, string workflowType) : IClientInterceptor
{
    public ClientOutboundInterceptor InterceptClient(ClientOutboundInterceptor nextInterceptor)
        => new Outbound(nextInterceptor, tenantId, workflowType);

    private sealed class Outbound(ClientOutboundInterceptor next, string tenantId, string workflowType)
        : ClientOutboundInterceptor(next)
    {
        public override Task<WorkflowHandle<TWorkflow, TResult>> StartWorkflowAsync<TWorkflow, TResult>(
            StartWorkflowInput input)
            => base.StartWorkflowAsync<TWorkflow, TResult>(
                input.Workflow == workflowType
                    ? input with { Headers = TenantHeaders.Set(input.Headers, TenantHeaders.Encode(tenantId)) }
                    : input);
    }
}

/// <summary>
/// Default client interceptor: stamps every workflow start and schedule with the ambient tenant
/// (<see cref="TemporalTenantScope"/> first, then <see cref="IAmbientTenantAccessor"/>). A start with no
/// tenant carries no header, and its activities then fail unless marked <see cref="CrossTenantActivityAttribute"/>.
/// </summary>
public sealed class AmbientTenantHeaderClientInterceptor(IAmbientTenantAccessor? accessor) : IClientInterceptor
{
    public ClientOutboundInterceptor InterceptClient(ClientOutboundInterceptor nextInterceptor)
        => new Outbound(nextInterceptor, accessor);

    private sealed class Outbound(ClientOutboundInterceptor next, IAmbientTenantAccessor? accessor)
        : ClientOutboundInterceptor(next)
    {
        public override Task<WorkflowHandle<TWorkflow, TResult>> StartWorkflowAsync<TWorkflow, TResult>(
            StartWorkflowInput input)
        {
            var tenantId = AmbientTenant();
            return base.StartWorkflowAsync<TWorkflow, TResult>(
                tenantId is null || TenantHeaders.Has(input.Headers)
                    ? input
                    : input with { Headers = TenantHeaders.Set(input.Headers, TenantHeaders.Encode(tenantId)) });
        }

        public override Task<ScheduleHandle> CreateScheduleAsync(CreateScheduleInput input)
        {
            var tenantId = AmbientTenant();
            if (tenantId is not null && input.Schedule.Action is ScheduleActionStartWorkflow action
                && action.Headers?.ContainsKey(TenantHeaders.Name) != true)
            {
                var headers = action.Headers is null
                    ? new Dictionary<string, IEncodedRawValue>()
                    : new Dictionary<string, IEncodedRawValue>(action.Headers);
                headers[TenantHeaders.Name] = new EncodedRawValue(DataConverter.Default, TenantHeaders.Encode(tenantId));
                input = input with { Schedule = input.Schedule with { Action = action with { Headers = headers } } };
            }

            return base.CreateScheduleAsync(input);
        }

        private string? AmbientTenant()
        {
            var tenantId = TemporalTenantScope.Current ?? accessor?.TenantId;
            return string.IsNullOrWhiteSpace(tenantId) ? null : tenantId;
        }
    }
}

/// <summary>
/// Default worker interceptor. Workflows forward their tenant header to activities, child workflows and
/// continue-as-new. Activities take the tenant only from the header and fail non-retryably
/// (TenantScopeRequired / TenantScopeMismatch) when it is missing or an argument names another tenant,
/// unless marked <see cref="CrossTenantActivityAttribute"/>.
/// </summary>
public sealed class TenantHeaderWorkerInterceptor(IServiceScopeFactory scopeFactory) : IWorkerInterceptor
{
    private const string SystemUser = "temporal-system";

    public WorkflowInboundInterceptor InterceptWorkflow(WorkflowInboundInterceptor nextInterceptor)
        => new WorkflowInbound(nextInterceptor);

    public ActivityInboundInterceptor InterceptActivity(ActivityInboundInterceptor nextInterceptor)
        => new ActivityInbound(nextInterceptor, scopeFactory);

    private sealed class WorkflowInbound(WorkflowInboundInterceptor next) : WorkflowInboundInterceptor(next)
    {
        public override void Init(WorkflowOutboundInterceptor outbound)
            => base.Init(new WorkflowOutbound(outbound));
    }

    private sealed class WorkflowOutbound(WorkflowOutboundInterceptor next) : WorkflowOutboundInterceptor(next)
    {
        public override Task<TResult> ScheduleActivityAsync<TResult>(ScheduleActivityInput input)
            => base.ScheduleActivityAsync<TResult>(input with { Headers = Forward(input.Headers) });

        public override Task<TResult> ScheduleLocalActivityAsync<TResult>(ScheduleLocalActivityInput input)
            => base.ScheduleLocalActivityAsync<TResult>(input with { Headers = Forward(input.Headers) });

        public override Task<ChildWorkflowHandle<TWorkflow, TResult>> StartChildWorkflowAsync<TWorkflow, TResult>(
            StartChildWorkflowInput input)
            => base.StartChildWorkflowAsync<TWorkflow, TResult>(input with { Headers = Forward(input.Headers) });

        public override ContinueAsNewException CreateContinueAsNewException(CreateContinueAsNewExceptionInput input)
            => base.CreateContinueAsNewException(input with { Headers = Forward(input.Headers) });

        private static IDictionary<string, Payload>? Forward(IDictionary<string, Payload>? headers)
            => Workflow.Info.Headers is { } source && source.TryGetValue(TenantHeaders.Name, out var tenant)
                ? TenantHeaders.Set(headers, tenant)
                : headers;
    }

    private sealed class ActivityInbound(ActivityInboundInterceptor next, IServiceScopeFactory scopeFactory)
        : ActivityInboundInterceptor(next)
    {
        public override async Task<object?> ExecuteActivityAsync(ExecuteActivityInput input)
        {
            var crossTenant = IsCrossTenant(input.Activity);
            string? tenantId = null;
            if (TenantHeaders.Has(input.Headers))
                tenantId = TenantHeaders.Decode(input.Headers![TenantHeaders.Name]);
            else if (!crossTenant)
                throw TenantHeaders.Invalid();

            if (tenantId is not null)
                TenantHeaders.AssertArgumentsMatch(input.Args, tenantId);

            using var scope = scopeFactory.CreateScope();
            var services = scope.ServiceProvider;
            var tenantScope = services.GetService<ITenantScopeSetter>();
            var userContext = services.GetService<ITenantContextSetter>();
            var companyScope = services.GetService<ICompanyScopeSetter>();
            var logger = services.GetService<ILoggerFactory>()?.CreateLogger<TenantHeaderWorkerInterceptor>();
            var companyId = TopLevelValue(input.Args, "CompanyId");

            using var logScope = logger?.BeginScope(LogScope(tenantId, companyId, input.Activity.Name));
            try
            {
                if (tenantId is not null)
                {
                    tenantScope?.SetTenantScope(tenantId);
                    userContext?.SetTenantContext(
                        tenantId,
                        TopLevelValue(input.Args, "UserEmail") ?? SystemUser,
                        TopLevelValue(input.Args, "UserName") ?? SystemUser,
                        TopLevelValue(input.Args, "UserId") ?? SystemUser);
                }

                if (companyId is null)
                    companyScope?.SetCompanyScope(null, null, filterActive: false);
                else
                    companyScope?.SetCompanyScope(companyId, [companyId], filterActive: true);

                return await base.ExecuteActivityAsync(input);
            }
            finally
            {
                companyScope?.ClearCompanyScope();
                userContext?.ClearTenantContext();
                tenantScope?.ClearTenantScope();
            }
        }

        private static bool IsCrossTenant(ActivityDefinition activity)
            => activity.MethodInfo is { } method
               && (method.IsDefined(typeof(CrossTenantActivityAttribute), inherit: true)
                   || method.DeclaringType?.IsDefined(typeof(CrossTenantActivityAttribute), inherit: true) == true);

        private static string? TopLevelValue(object?[] args, string propertyName)
        {
            foreach (var arg in args)
            {
                if (arg is null) continue;
                var value = TenantHeaders.PropertyValue(arg, propertyName);
                if (value is not null) return value;
            }
            return null;
        }

        private static List<KeyValuePair<string, object>> LogScope(string? tenantId, string? companyId, string activityType)
        {
            var items = new List<KeyValuePair<string, object>>(4) { new("ActivityType", activityType) };
            if (tenantId is not null) items.Add(new("TenantId", tenantId));
            if (companyId is not null) items.Add(new("CompanyId", companyId));
            var traceId = Activity.Current?.TraceId.ToString();
            if (!string.IsNullOrWhiteSpace(traceId)) items.Add(new("TraceId", traceId));
            return items;
        }
    }
}

internal static class TenantHeaders
{
    internal const string Name = "qface-tenant-id";
    private static readonly IPayloadConverter Converter = DataConverter.Default.PayloadConverter;

    internal static Payload Encode(string tenantId)
        => IsValid(tenantId) ? Converter.ToPayload(tenantId) : throw Invalid();

    internal static string Decode(Payload payload)
    {
        string? tenantId;
        try
        {
            tenantId = Converter.ToValue(payload, typeof(string)) as string;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw Invalid();
        }

        return IsValid(tenantId) ? tenantId! : throw Invalid();
    }

    internal static bool Has(IReadOnlyDictionary<string, Payload>? headers)
        => headers is not null && headers.ContainsKey(Name);

    internal static bool Has(IDictionary<string, Payload>? headers)
        => headers is not null && headers.ContainsKey(Name);

    internal static IDictionary<string, Payload> Set(IDictionary<string, Payload>? headers, Payload tenant)
    {
        var result = headers is null ? new Dictionary<string, Payload>() : new Dictionary<string, Payload>(headers);
        result[Name] = tenant;
        return result;
    }

    /// <summary>Rejects an argument, or any item of a collection argument, whose TenantId is not the header tenant.</summary>
    internal static void AssertArgumentsMatch(object?[] args, string tenantId)
    {
        foreach (var arg in args)
        {
            if (arg is null or string) continue;
            Check(arg, tenantId);
            if (arg is IEnumerable items)
            {
                foreach (var item in items)
                {
                    if (item is not null and not string) Check(item, tenantId);
                }
            }
        }
    }

    internal static string? PropertyValue(object instance, string propertyName)
    {
        var value = instance.GetType().GetProperty(propertyName)?.GetValue(instance)?.ToString();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void Check(object instance, string tenantId)
    {
        var argumentTenant = PropertyValue(instance, "TenantId");
        if (argumentTenant is not null && !string.Equals(argumentTenant, tenantId, StringComparison.OrdinalIgnoreCase))
            throw new ApplicationFailureException(
                "An activity argument belongs to a different tenant than the tenant header.",
                errorType: "TenantScopeMismatch",
                nonRetryable: true);
    }

    private static bool IsValid(string? tenantId)
        => tenantId is { Length: > 0 and <= 128 } && tenantId.All(ch => !char.IsWhiteSpace(ch) && !char.IsControl(ch));

    internal static ApplicationFailureException Invalid()
        => new("A valid tenant header is required.", errorType: "TenantScopeRequired", nonRetryable: true);
}
