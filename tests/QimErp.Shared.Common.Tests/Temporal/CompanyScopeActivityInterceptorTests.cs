using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QFace.Sdk.Temporal.Interceptors;
using QimErp.Shared.Common.Activities.Inventory;
using QimErp.Shared.Common.Services.MultiTenancy;
using Temporalio.Activities;
using Temporalio.Converters;
using Temporalio.Worker.Interceptors;
using Xunit;

namespace QimErp.Shared.Common.Tests.Temporal;

public sealed class CompanyScopeActivityInterceptorTests
{
    private const string TenantA = "tenant-aaa-111";
    private const string CompanyA = "company-a";
    private const string CompanyB = "company-b";

    private record InputWithCompany(string TenantId, string CompanyId);
    private record InputWithoutCompany(string TenantId);
    private record BatchItem(string TenantId, string CompanyId);

    private static async Task<CompanyScope?> RunAsync(object payload)
    {
        var companyContext = new CompanyContext();

        var services = new ServiceCollection();
        services.AddSingleton<ICompanyScopeSetter>(companyContext);
        services.AddSingleton<ITenantScopeSetter>(new TenantContext());
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        var sp = services.BuildServiceProvider();

        var interceptor = new TenantHeaderWorkerInterceptor(sp.GetRequiredService<IServiceScopeFactory>());

        CompanyScope? observed = null;
        var terminal = new TerminalInterceptor(() => observed = companyContext.Current);

        var wrapped = interceptor.InterceptActivity(terminal);
        await wrapped.ExecuteActivityAsync(MakeInput(payload));
        return observed;
    }

    [Fact(DisplayName = "Activity request carrying CompanyId seeds an active company scope")]
    public async Task Seeds_company_scope_from_request()
    {
        var scope = await RunAsync(new InputWithCompany(TenantA, CompanyA));

        scope!.FilterActive.Should().BeTrue();
        scope.MultiCompanyEnabled.Should().BeTrue();
        scope.ActiveCompanyId.Should().Be(CompanyA);
        scope.AllowedCompanyIds.Should().BeEquivalentTo([string.Empty, CompanyA]);
    }

    [Fact(DisplayName = "A supplier sync read from its Temporal payload runs in the owning company's scope")]
    public async Task Vendor_sync_request_seeds_company_scope()
    {
        var scope = await RunAsync(ThroughTemporal(
            new VendorSyncRequest { TenantId = TenantA, CompanyId = CompanyA, CompanyStated = true }));

        scope!.FilterActive.Should().BeTrue();
        scope.ActiveCompanyId.Should().Be(CompanyA);
    }

    [Fact(DisplayName = "A supplier sync stated as shared leaves the company filter inactive")]
    public async Task Shared_vendor_sync_request_leaves_filter_inactive()
    {
        var scope = await RunAsync(ThroughTemporal(
            new VendorSyncRequest { TenantId = TenantA, CompanyStated = true }));

        scope!.FilterActive.Should().BeFalse();
        scope.ActiveCompanyId.Should().BeNull();
    }

    [Fact(DisplayName = "Activity request without CompanyId leaves the company filter inactive")]
    public async Task No_company_id_leaves_filter_inactive()
    {
        var scope = await RunAsync(new InputWithoutCompany(TenantA));

        scope!.FilterActive.Should().BeFalse();
        scope.MultiCompanyEnabled.Should().BeFalse(
            "an activity with no CompanyId must behave exactly as it did before multi-company");
        scope.ActiveCompanyId.Should().BeNull();
    }

    [Fact(DisplayName = "CRITICAL: a collection-valued activity arg does not inherit element[0]'s CompanyId")]
    public async Task Collection_arg_does_not_inherit_first_element_company()
    {
        var batch = new List<BatchItem>
        {
            new(TenantA, CompanyA),
            new(TenantA, CompanyB)
        };

        var scope = await RunAsync(batch);

        scope!.ActiveCompanyId.Should().BeNull(
            "a bulk batch is single-tenant by construction but NOT single-company — probing " +
            "element[0] would stamp the whole batch with one company's id");
        scope.FilterActive.Should().BeFalse();
    }

    [Fact(DisplayName = "Company scope is cleared after the activity completes")]
    public async Task Clears_company_scope_after_activity()
    {
        var companyContext = new CompanyContext();

        var services = new ServiceCollection();
        services.AddSingleton<ICompanyScopeSetter>(companyContext);
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        var sp = services.BuildServiceProvider();

        var interceptor = new TenantHeaderWorkerInterceptor(sp.GetRequiredService<IServiceScopeFactory>());
        var wrapped = interceptor.InterceptActivity(new TerminalInterceptor(() => { }));
        await wrapped.ExecuteActivityAsync(MakeInput(new InputWithCompany(TenantA, CompanyA)));

        companyContext.Current.Should().BeSameAs(CompanyScope.Inactive);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static VendorSyncRequest ThroughTemporal(VendorSyncRequest request)
    {
        var converter = DataConverter.Default.PayloadConverter;
        return (VendorSyncRequest)converter.ToValue(converter.ToPayload(request), typeof(VendorSyncRequest))!;
    }

    private static ExecuteActivityInput MakeInput(object payload, string? tenantHeader = TenantA)
    {
        var activity = ActivityDefinition.Create("TestActivity", typeof(object), [payload.GetType()], 1, _ => null);
        var headers = tenantHeader is null
            ? new Dictionary<string, Temporalio.Api.Common.V1.Payload>()
            : new Dictionary<string, Temporalio.Api.Common.V1.Payload> { [TenantHeaders.Name] = TenantHeaders.Encode(tenantHeader) };
        return new ExecuteActivityInput(activity, [payload], headers);
    }

    private sealed class TerminalInterceptor(Action onExecute) : ActivityInboundInterceptor(null!)
    {
        public override Task<object?> ExecuteActivityAsync(ExecuteActivityInput input)
        {
            onExecute();
            return Task.FromResult<object?>(null);
        }
    }
}
