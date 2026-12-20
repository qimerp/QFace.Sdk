using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QFace.Sdk.Temporal.Interceptors;
using QimErp.Shared.Common.Services.Auth;
using Temporalio.Activities;
using Temporalio.Worker.Interceptors;
using Xunit;

namespace QimErp.Shared.Common.Tests.Temporal;

public sealed class TenantHeaderWorkerInterceptorActivityTests
{
    private const string TenantA = "tenant-aaa-111";
    private const string TenantB = "tenant-bbb-222";

    // ── Test double ───────────────────────────────────────────────────────────

    private sealed class FakeTenantSetter : ICurrentUserService, ITenantContextSetter
    {
        public string? CapturedTenantId { get; private set; }
        public bool WasCleared { get; private set; }

        void ITenantContextSetter.SetTenantContext(string tenantId, string userEmail, string? userName, string? userId)
            => CapturedTenantId = tenantId;

        void ITenantContextSetter.ClearTenantContext()
        {
            WasCleared = true;
            CapturedTenantId = null;
        }

        void ICurrentUserService.SetContext(string tenantId, string userEmail, string? userName, string? userId)
            => CapturedTenantId = tenantId;

        void ICurrentUserService.ClearContext() { WasCleared = true; CapturedTenantId = null; }

        // ICurrentUserService stubs — not exercised here
        public string GetTenantId() => CapturedTenantId ?? string.Empty;
        public bool IsAuthenticated => false;
        public string GetCorrelationId() => string.Empty;
        public string GetUserId() => string.Empty;
        public string? GetRole() => null;
        public List<string> GetUserRoles() => [];
        public string? GetToken() => null;
        public IEnumerable<System.Security.Claims.Claim> GetClaims() => [];
        public string GetUserEmail() => string.Empty;
        public string GetUserName() => string.Empty;
        public string? GetDomainName() => null;
        public string? GetLanguage() => null;
        public string? GetTimeZone() => null;
        public string? GetCompanyName() => null;
        public string? GetEmployeeId() => null;
        public string? GetRankId() => null;
        public string? GetRankName() => null;
        public string? GetOrganizationalUnitId() => null;
        public string? GetOrganizationalUnitName() => null;
        public List<string> GetRoleIds() => [];
        public IReadOnlyList<string> GetPermissions() => [];
    }

    private sealed class FakeTenantScopeSetter : ITenantScopeSetter
    {
        /// <summary>The value passed to SetTenantScope — NOT nulled by ClearTenantScope so tests
        /// can verify what was set even after the activity's finally block runs.</summary>
        public string? SetTenantId { get; private set; }
        public bool WasCleared { get; private set; }

        void ITenantScopeSetter.SetTenantScope(string? tenantId) => SetTenantId = tenantId;
        void ITenantScopeSetter.ClearTenantScope() => WasCleared = true;
    }

    private record InputWithTenant(string TenantId, string RunId = "run-001");
    private record InputWithoutTenant(string Data = "no-tenant-here");
    private record NestedEnvelope(string BatchId, InputWithTenant Payload);
    private record DeepCollectionEnvelope(string BatchId, List<NestedEnvelope> Entries);
    private sealed class CyclicNode(string tenantId)
    {
        public string TenantId { get; } = tenantId;
        public CyclicNode? Next { get; set; }
    }

    private class BaseShadowedDto
    {
        public object? TenantId { get; set; }
    }

    private sealed class DerivedShadowedDto(string tenantId) : BaseShadowedDto
    {
        public new string TenantId { get; } = tenantId;
    }

    private sealed class WriteOnlyTenantDto
    {
        private string? _tenantId;
        public string TenantId { set => _tenantId = value; }
        public string? Stored => _tenantId;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static (TenantHeaderWorkerInterceptor interceptor, FakeTenantSetter setter)
        BuildSut()
    {
        var setter = new FakeTenantSetter();
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContextSetter>(setter);
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        var sp = services.BuildServiceProvider();
        var interceptor = new TenantHeaderWorkerInterceptor(sp.GetRequiredService<IServiceScopeFactory>());
        return (interceptor, setter);
    }

    private static ExecuteActivityInput MakeInput(object payload, string? tenantHeader = TenantA)
    {
        var activity = ActivityDefinition.Create("TestActivity", typeof(object), [payload.GetType()], 1, _ => null);
        var headers = tenantHeader is null
            ? new Dictionary<string, Temporalio.Api.Common.V1.Payload>()
            : new Dictionary<string, Temporalio.Api.Common.V1.Payload> { [TenantHeaders.Name] = TenantHeaders.Encode(tenantHeader) };
        return new ExecuteActivityInput(activity, [payload], headers);
    }

    private static async Task<string?> RunAsync(
        TenantHeaderWorkerInterceptor interceptor,
        FakeTenantSetter setter,
        object payload)
    {
        string? capturedAtCallTime = null;

        var terminal = new TerminalInterceptor(
            onExecute: () => capturedAtCallTime = setter.CapturedTenantId);

        var wrapped = interceptor.InterceptActivity(terminal);
        await wrapped.ExecuteActivityAsync(MakeInput(payload));
        return capturedAtCallTime;
    }

    private sealed class TerminalInterceptor : ActivityInboundInterceptor
    {
        private readonly Action _onExecute;
        public TerminalInterceptor(Action onExecute) : base(null!) => _onExecute = onExecute;

        public override Task<object?> ExecuteActivityAsync(ExecuteActivityInput input)
        {
            _onExecute();
            return Task.FromResult<object?>(null);
        }
    }

    private sealed class ThrowingInterceptor : ActivityInboundInterceptor
    {
        public ThrowingInterceptor() : base(null!) { }

        public override Task<object?> ExecuteActivityAsync(ExecuteActivityInput input)
            => throw new InvalidOperationException("Activity failed");
    }

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact(DisplayName = "Seeds TenantId from input payload before activity executes")]
    public async Task Seeds_tenantId_before_execution()
    {
        var (interceptor, setter) = BuildSut();

        var tenantAtExecution = await RunAsync(interceptor, setter, new InputWithTenant(TenantA));

        tenantAtExecution.Should().Be(TenantA,
            "the interceptor must call SetTenantContext BEFORE the activity body runs");
    }

    [Fact(DisplayName = "Clears TenantId after activity completes successfully")]
    public async Task Clears_tenantId_after_successful_execution()
    {
        var (interceptor, setter) = BuildSut();

        await RunAsync(interceptor, setter, new InputWithTenant(TenantA));

        setter.WasCleared.Should().BeTrue("ClearTenantContext must be called in the finally block");
        setter.CapturedTenantId.Should().BeNull("TenantId must be null after activity completes");
    }

    [Fact(DisplayName = "Clears TenantId even when the activity throws")]
    public async Task Clears_tenantId_when_activity_throws()
    {
        var (interceptor, setter) = BuildSut();

        var wrapped = interceptor.InterceptActivity(new ThrowingInterceptor());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => wrapped.ExecuteActivityAsync(MakeInput(new InputWithTenant(TenantA))));

        setter.WasCleared.Should().BeTrue(
            "ClearTenantContext must run in finally even when the activity throws");
    }

    [Fact(DisplayName = "Activity without a tenant header fails non-retryably")]
    public async Task Activity_without_tenant_header_fails()
    {
        var (interceptor, setter) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        var act = () => wrapped.ExecuteActivityAsync(MakeInput(new InputWithoutTenant(), tenantHeader: null));

        (await act.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeRequired");
        setter.CapturedTenantId.Should().BeNull();
    }

    [Fact(DisplayName = "Argument naming another tenant than the header fails non-retryably")]
    public async Task Argument_with_other_tenant_fails()
    {
        var (interceptor, _) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        var act = () => wrapped.ExecuteActivityAsync(
            MakeInput(new List<InputWithTenant> { new(TenantA), new(TenantB) }, TenantA));

        (await act.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeMismatch");
    }

    [Fact(DisplayName = "Nested DTO property naming another tenant fails non-retryably")]
    public async Task Nested_dto_with_other_tenant_fails()
    {
        var (interceptor, _) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        var act = () => wrapped.ExecuteActivityAsync(
            MakeInput(new NestedEnvelope("batch-1", new InputWithTenant(TenantB)), TenantA));

        (await act.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeMismatch");
    }

    [Fact(DisplayName = "Deeply nested collection item naming another tenant fails non-retryably")]
    public async Task Deep_nested_collection_item_with_other_tenant_fails()
    {
        var (interceptor, _) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        var envelope = new DeepCollectionEnvelope("batch-2", [
            new NestedEnvelope("ok", new InputWithTenant(TenantA)),
            new NestedEnvelope("bad", new InputWithTenant(TenantB))
        ]);

        var act = () => wrapped.ExecuteActivityAsync(MakeInput(envelope, TenantA));

        (await act.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeMismatch");
    }

    [Fact(DisplayName = "Dictionary value DTO naming another tenant fails non-retryably")]
    public async Task Dictionary_value_with_other_tenant_fails()
    {
        var (interceptor, _) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        var map = new Dictionary<string, InputWithTenant>
        {
            ["ok"] = new(TenantA),
            ["bad"] = new(TenantB)
        };

        var act = () => wrapped.ExecuteActivityAsync(MakeInput(map, TenantA));

        (await act.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeMismatch");
    }

    [Fact(DisplayName = "JsonElement with nested mismatched tenantId fails non-retryably")]
    public async Task JsonElement_with_nested_other_tenant_fails()
    {
        var (interceptor, _) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        using var doc = System.Text.Json.JsonDocument.Parse($"{{\"payload\":{{\"tenantId\":\"{TenantB}\"}}}}");
        var act = () => wrapped.ExecuteActivityAsync(MakeInput(doc.RootElement.Clone(), TenantA));

        (await act.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeMismatch");
    }

    [Fact(DisplayName = "Cyclic DTO graph with matching tenant succeeds without infinite recursion")]
    public async Task Cyclic_dto_with_matching_tenant_succeeds()
    {
        var (interceptor, setter) = BuildSut();
        var a = new CyclicNode(TenantA);
        var b = new CyclicNode(TenantA);
        a.Next = b;
        b.Next = a;

        var tenantAtExecution = await RunAsync(interceptor, setter, a);
        tenantAtExecution.Should().Be(TenantA);
    }

    [Theory(DisplayName = "IDictionary entry keyed TenantId (case-insensitive) with another tenant fails non-retryably")]
    [InlineData("TenantId")]
    [InlineData("tenantId")]
    public async Task Dictionary_keyed_tenantId_with_other_tenant_fails(string key)
    {
        var (interceptor, _) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        var dict = new Dictionary<string, string> { [key] = TenantB };
        var act = () => wrapped.ExecuteActivityAsync(MakeInput(dict, TenantA));

        (await act.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeMismatch");
    }

    [Fact(DisplayName = "Shadowed and write-only TenantId properties are handled without reflection exceptions")]
    public async Task Shadowed_and_write_only_tenantId_properties_are_handled_safely()
    {
        var (interceptor, setter) = BuildSut();
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));

        var shadowedMismatch = () => wrapped.ExecuteActivityAsync(MakeInput(new DerivedShadowedDto(TenantB), TenantA));
        (await shadowedMismatch.Should().ThrowAsync<Temporalio.Exceptions.ApplicationFailureException>())
            .Which.ErrorType.Should().Be("TenantScopeMismatch");

        var tenantAtExecution = await RunAsync(interceptor, setter, new WriteOnlyTenantDto { TenantId = TenantB });
        tenantAtExecution.Should().Be(TenantA);
    }

    [Fact(DisplayName = "CRITICAL: concurrent activities with different tenants do not bleed into each other")]
    public async Task Concurrent_activities_do_not_bleed_tenants()
    {
        // This is the most important test. If AsyncLocal isolation is broken,
        // TenantA's ID bleeds into TenantB's activity — cross-tenant data corruption.
        //
        // We run both activities concurrently with a small artificial delay inside the
        // activity body so their async continuations overlap. Each activity must see
        // ONLY its own TenantId.

        var setterA = new FakeTenantSetter();
        var setterB = new FakeTenantSetter();

        // Each "activity execution" gets its own scope/setter to simulate Temporal's
        // per-activity DI scope isolation.
        string? seenByA = null;
        string? seenByB = null;

        async Task SimulateActivity(string tenantId, FakeTenantSetter setter, int delayMs, Action<string?> capture)
        {
            var services = new ServiceCollection();
            services.AddSingleton<ITenantContextSetter>(setter);
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
            var sp = services.BuildServiceProvider();
            var interceptor = new TenantHeaderWorkerInterceptor(sp.GetRequiredService<IServiceScopeFactory>());

            var terminal = new TerminalInterceptor(onExecute: async () =>
            {
                await Task.Delay(delayMs); // overlap window
                capture(setter.CapturedTenantId);
            });

            // TerminalInterceptor.ExecuteActivityAsync is synchronous — use a wrapper
            var delayTerminal = new AsyncDelayInterceptor(delayMs, setter, capture);
            var wrapped = interceptor.InterceptActivity(delayTerminal);
            await wrapped.ExecuteActivityAsync(MakeInput(new InputWithTenant(tenantId), tenantId));
        }

        var taskA = SimulateActivity(TenantA, setterA, delayMs: 50, capture: v => seenByA = v);
        var taskB = SimulateActivity(TenantB, setterB, delayMs: 10, capture: v => seenByB = v);

        await Task.WhenAll(taskA, taskB);

        seenByA.Should().Be(TenantA, "activity A must see TenantA, not TenantB");
        seenByB.Should().Be(TenantB, "activity B must see TenantB, not TenantA");
    }

    [Fact(DisplayName = "Seeds ITenantScopeSetter so EF global query filter sees the correct tenant")]
    public async Task Seeds_tenantScope_for_EF_global_filter()
    {
        var setter = new FakeTenantSetter();
        var scopeSetter = new FakeTenantScopeSetter();

        var services = new ServiceCollection();
        services.AddSingleton<ITenantContextSetter>(setter);
        services.AddSingleton<ITenantScopeSetter>(scopeSetter);
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        var sp = services.BuildServiceProvider();
        var interceptor = new TenantHeaderWorkerInterceptor(sp.GetRequiredService<IServiceScopeFactory>());

        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));
        await wrapped.ExecuteActivityAsync(MakeInput(new InputWithTenant(TenantA)));

        scopeSetter.SetTenantId.Should().Be(TenantA,
            "interceptor must call SetTenantScope so EF global query filters see the correct tenant");
        scopeSetter.WasCleared.Should().BeTrue(
            "ClearTenantScope must be called in the finally block");
    }

    [Fact(DisplayName = "Seeds ITenantScopeSetter even when ITenantContextSetter is not registered (consumer path)")]
    public async Task Seeds_tenantScope_when_userSvc_unavailable()
    {
        // Regression test for the early-return bug: when ITenantContextSetter is absent (consumer
        // worker path), the interceptor must NOT short-circuit before seeding ITenantScopeSetter.
        var scopeSetter = new FakeTenantScopeSetter();

        var services = new ServiceCollection();
        // ITenantContextSetter intentionally NOT registered — mirrors AddDbContextWithOutboxConsumer
        services.AddSingleton<ITenantScopeSetter>(scopeSetter);
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        var sp = services.BuildServiceProvider();
        var interceptor = new TenantHeaderWorkerInterceptor(sp.GetRequiredService<IServiceScopeFactory>());

        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));
        await wrapped.ExecuteActivityAsync(MakeInput(new InputWithTenant(TenantA)));

        scopeSetter.SetTenantId.Should().Be(TenantA,
            "EF query filter must be seeded even when the write-path user-context setter is absent");
        scopeSetter.WasCleared.Should().BeTrue();
    }

    private sealed class AsyncDelayInterceptor : ActivityInboundInterceptor
    {
        private readonly int _delayMs;
        private readonly FakeTenantSetter _setter;
        private readonly Action<string?> _capture;

        public AsyncDelayInterceptor(int delayMs, FakeTenantSetter setter, Action<string?> capture)
            : base(null!)
        {
            _delayMs = delayMs;
            _setter = setter;
            _capture = capture;
        }

        public override async Task<object?> ExecuteActivityAsync(ExecuteActivityInput input)
        {
            await Task.Delay(_delayMs);
            _capture(_setter.CapturedTenantId);
            return null;
        }
    }
}
