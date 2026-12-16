using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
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

/// <summary>Stamps starts and schedules with the ambient tenant; with no tenant there is no header and activities fail unless marked CrossTenantActivityAttribute.</summary>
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

/// <summary>Activities take the tenant only from the header and fail non-retryably when it is missing or an argument names another tenant, unless marked CrossTenantActivityAttribute.</summary>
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

            if (tenantId is not null && !crossTenant)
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

    private const int MaxInspectionDepth = 8;
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> InspectablePropertiesCache = new();

    /// <summary>Recursively rejects any argument, nested DTO, or collection item whose TenantId disagrees with the header tenant.</summary>
    internal static void AssertArgumentsMatch(object?[] args, string tenantId)
    {
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach (var arg in args)
        {
            Inspect(arg, tenantId, visited, depth: 0);
        }
    }

    private static void Inspect(object? instance, string tenantId, HashSet<object> visited, int depth)
    {
        if (instance is null || depth > MaxInspectionDepth)
            return;

        if (instance is JsonElement jsonElement)
        {
            InspectJson(jsonElement, tenantId, depth);
            return;
        }

        var type = instance.GetType();
        if (IsLeafType(type))
            return;

        if (!type.IsValueType && !visited.Add(instance))
            return;

        Check(instance, tenantId);

        if (instance is IDictionary dict)
        {
            foreach (DictionaryEntry entry in dict)
            {
                if (entry.Key is string key &&
                    string.Equals(key, "TenantId", StringComparison.OrdinalIgnoreCase))
                {
                    var argumentTenant = entry.Value?.ToString();
                    if (!string.IsNullOrWhiteSpace(argumentTenant) &&
                        !string.Equals(argumentTenant, tenantId, StringComparison.OrdinalIgnoreCase))
                    {
                        throw TenantMismatch();
                    }
                }
                else
                {
                    Inspect(entry.Key, tenantId, visited, depth + 1);
                    Inspect(entry.Value, tenantId, visited, depth + 1);
                }
            }
            return;
        }

        if (instance is IEnumerable items)
        {
            foreach (var item in items)
            {
                Inspect(item, tenantId, visited, depth + 1);
            }
            return;
        }

        if (instance is ITuple tuple)
        {
            for (var i = 0; i < tuple.Length; i++)
            {
                Inspect(tuple[i], tenantId, visited, depth + 1);
            }
            return;
        }

        foreach (var property in GetInspectableProperties(type))
        {
            object? value;
            try
            {
                value = property.GetValue(instance);
            }
            catch (Exception ex) when (ex is TargetInvocationException or NotSupportedException)
            {
                continue;
            }

            if (value is not null)
                Inspect(value, tenantId, visited, depth + 1);
        }
    }

    private static void InspectJson(JsonElement element, string tenantId, int depth)
    {
        if (depth > MaxInspectionDepth)
            return;

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, "TenantId", StringComparison.OrdinalIgnoreCase) &&
                        property.Value.ValueKind == JsonValueKind.String)
                    {
                        var argumentTenant = property.Value.GetString();
                        if (!string.IsNullOrWhiteSpace(argumentTenant) &&
                            !string.Equals(argumentTenant, tenantId, StringComparison.OrdinalIgnoreCase))
                        {
                            throw TenantMismatch();
                        }
                    }
                    else if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    {
                        InspectJson(property.Value, tenantId, depth + 1);
                    }
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    InspectJson(item, tenantId, depth + 1);
                }
                break;
        }
    }

    private static PropertyInfo[] GetInspectableProperties(Type type) =>
        InspectablePropertiesCache.GetOrAdd(type, static t =>
            t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead
                    && p.GetIndexParameters().Length == 0
                    && !p.PropertyType.IsByRefLike
                    && !string.Equals(p.Name, "TenantId", StringComparison.Ordinal)
                    && !IsLeafType(p.PropertyType))
                .ToArray());

    private static bool IsLeafType(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying.IsPrimitive
            || underlying.IsEnum
            || underlying == typeof(string)
            || underlying == typeof(decimal)
            || underlying == typeof(DateTime)
            || underlying == typeof(DateTimeOffset)
            || underlying == typeof(DateOnly)
            || underlying == typeof(TimeOnly)
            || underlying == typeof(TimeSpan)
            || underlying == typeof(Guid)
            || underlying == typeof(Uri)
            || underlying == typeof(Version)
            || underlying == typeof(CancellationToken)
            || underlying == typeof(byte[])
            || typeof(MemberInfo).IsAssignableFrom(underlying)
            || typeof(Delegate).IsAssignableFrom(underlying)
            || typeof(Stream).IsAssignableFrom(underlying)
            || typeof(Task).IsAssignableFrom(underlying);
    }

    internal static string? PropertyValue(object instance, string propertyName)
    {
        PropertyInfo? property;
        try
        {
            property = instance.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        }
        catch (AmbiguousMatchException)
        {
            property = instance.GetType()
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(p => p.Name == propertyName && p.CanRead && p.GetIndexParameters().Length == 0);
        }

        if (property is null || !property.CanRead || property.GetIndexParameters().Length > 0)
            return null;

        var value = property.GetValue(instance)?.ToString();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void Check(object instance, string tenantId)
    {
        var argumentTenant = PropertyValue(instance, "TenantId");
        if (argumentTenant is not null && !string.Equals(argumentTenant, tenantId, StringComparison.OrdinalIgnoreCase))
            throw TenantMismatch();
    }

    private static ApplicationFailureException TenantMismatch() =>
        new(
            "An activity argument belongs to a different tenant than the tenant header.",
            errorType: "TenantScopeMismatch",
            nonRetryable: true);

    private static bool IsValid(string? tenantId)
        => tenantId is { Length: > 0 and <= 128 } && tenantId.All(ch => !char.IsWhiteSpace(ch) && !char.IsControl(ch));

    internal static ApplicationFailureException Invalid()
        => new("A valid tenant header is required.", errorType: "TenantScopeRequired", nonRetryable: true);
}
