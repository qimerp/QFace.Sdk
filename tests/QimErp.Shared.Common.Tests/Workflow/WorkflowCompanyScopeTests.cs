using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.ExceptionHandlers;
using QimErp.Shared.Common.Outbox;
using QimErp.Shared.Common.Outbox.Transports;
using QimErp.Shared.Common.Services;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.Services.Workflow.Temporal;
using QimErp.Shared.Common.Services.Workflow.Temporal.Approval;
using QimErp.Shared.Common.Sync;
using QimErp.Shared.Common.Workflow;
using QimErp.Shared.Common.Workflow.Entities;
using QimErp.Shared.Common.Workflow.Enums;
using Xunit;

namespace QimErp.Shared.Common.Tests.Workflow;

public sealed class WorkflowCompanyScopeTests : IDisposable
{
    private const string Tenant = "company-approval-tenant";
    private const string Code = "APPROVE-WF";
    private const string CompanyA = "11111111-1111-1111-1111-111111111111";
    private const string CompanyB = "22222222-2222-2222-2222-222222222222";

    public void Dispose() => new CompanyContext().Clear();

    [Fact]
    public void Outbox_round_trip_preserves_source_company_and_legacy_messages_have_no_implicit_company()
    {
        var company = Guid.NewGuid().ToString();
        var message = new WorkflowEventMessage { CompanyId = company, EntityType = "EmployeeLeaveRequest" };
        var decoded = JsonSerializer.Deserialize<WorkflowEventMessage>(JsonSerializer.Serialize(message))!;
        ApprovalWorkflowInput.From(decoded).CompanyId.Should().Be(company);
        var legacy = JsonSerializer.Deserialize<WorkflowEventMessage>("{}")!;
        ApprovalWorkflowInput.From(legacy).CompanyId.Should().BeNull();
    }

    [Fact]
    public void Workflow_configuration_is_tenant_metadata()
    {
        new WorkflowConfiguration().Should().BeAssignableTo<ITenantWideEntity>();
        new EntityWorkflowStep().Should().BeAssignableTo<ITenantWideEntity>();
    }

    [Theory]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("started by code")]
    public async Task The_started_approval_carries_the_company_of_the_saved_row_not_the_active_one(string start)
    {
        await using var harness = NewHarness("HR");
        var owner = await SeedAsync(harness, CompanyA);
        Activate(CompanyScope.AllCompanies(CompanyB));

        // The create case leaves the row blank, so only the stamp made during this save can supply its company.
        TestWorkflowEntity document = start == "create" ? NewDocument() : owner;
        if (start != "started by code")
            harness.ConfigCache.SetConfig("HR", Config(create: start == "create"));
        if (start == "create")
            harness.Context.Add(document);
        else if (start == "update")
            document.Amount = 9000;
        else
            document.WorkflowStatus = WorkflowStatus.InProgress;

        using (CompanyStampScope.EnterCompanyOf(owner))
            await harness.Context.SaveChangesAsync();

        document.CompanyId.Should().Be(CompanyA);
        (await DeliverAsync(harness)).CompanyId.Should().Be(CompanyA);
    }

    [Fact]
    public async Task A_document_without_a_company_is_refused_when_the_tenant_has_several_and_nothing_is_saved()
    {
        await using var harness = NewHarness("HR");
        var document = await SeedAsync(harness, company: "");
        Activate(CompanyScope.AllCompanies(CompanyB));

        document.Title = "An edit that starts no approval";
        await harness.Context.SaveChangesAsync();

        document.Title = "Submitted";
        document.WorkflowStatus = WorkflowStatus.InProgress;
        var refusal = (await harness.Context.Invoking(c => c.SaveChangesAsync())
            .Should().ThrowAsync<WorkflowCompanyMissingException>()).Which;

        harness.Context.ChangeTracker.Clear();
        var saved = await harness.Context.Entities.SingleAsync();
        saved.Title.Should().Be("An edit that starts no approval");
        saved.WorkflowStatus.Should().Be(WorkflowStatus.Approved);
        (await ApprovalRows(harness).CountAsync()).Should().Be(0);

        BulkSyncRunner.Classify(refusal).Should().Be((BulkSyncReasons.Validation, false));

        var http = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance).TryHandleAsync(http, refusal, default);
        http.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        http.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(http.Response.Body);
        body.RootElement.GetProperty("title").GetString().Should().Be("This record has no company");
        body.RootElement.GetProperty("detail").GetString()
            .Should().Be("This test workflow entity has no company. Set its company, then submit again.");
    }

    [Fact]
    public async Task Set_up_shared_by_the_group_needs_no_company()
    {
        await using var harness = NewHarness("HR");
        var rank = await SeedAsync(harness, company: "", new Rank());
        Activate(CompanyScope.AllCompanies(CompanyB));

        rank.WorkflowStatus = WorkflowStatus.InProgress;
        await harness.Context.SaveChangesAsync();

        (await DeliverAsync(harness)).CompanyId.Should().BeNull();
        WorkflowCompanyOptionalTypes.All.Should().Contain([("HR", "CompanyNews"), ("Leave", "LeaveType")])
            .And.NotContain([("Payroll", "SalaryStructure"), ("Payroll", "GradeSalaryStep"), ("Performance", "AppraisalPeriod")]);
    }

    [Fact]
    public async Task A_tenant_with_one_company_sends_no_company_for_a_blank_row()
    {
        await using var harness = NewHarness("HR");
        harness.ConfigCache.SetConfig("HR", Config(create: true));
        harness.Context.Add(NewDocument());

        await harness.Context.SaveChangesAsync();

        (await ApprovalRows(harness).SingleAsync()).Payload.Should().NotContainEquivalentOf("companyId");
    }

    [Fact]
    public async Task A_tenant_with_one_company_sends_the_company_its_row_carries()
    {
        await using var harness = NewHarness("HR");
        var document = await SeedAsync(harness, CompanyA);

        document.WorkflowStatus = WorkflowStatus.InProgress;
        await harness.Context.SaveChangesAsync();

        (await DeliverAsync(harness)).CompanyId.Should().Be(CompanyA);
    }

    [Fact]
    public async Task One_save_with_rows_of_two_companies_sends_each_approval_with_its_own()
    {
        await using var harness = NewHarness("HR");
        var first = await SeedAsync(harness, CompanyA);
        var second = await SeedAsync(harness, CompanyB);
        Activate(CompanyScope.AllCompanies(CompanyB));

        first.WorkflowStatus = WorkflowStatus.InProgress;
        second.WorkflowStatus = WorkflowStatus.InProgress;
        await harness.Context.SaveChangesAsync();

        var sent = new List<(string? EntityId, string? CompanyId)>();
        foreach (var row in await ApprovalRows(harness).ToListAsync())
        {
            var input = await DeliverAsync(row);
            sent.Add((input.EntityId, input.CompanyId));
        }
        sent.Should().BeEquivalentTo([(first.Id.ToString(), CompanyA), (second.Id.ToString(), CompanyB)]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(CompanyB)]
    public void The_company_of_the_row_wins_over_what_a_module_rule_returned(string? fromModuleRule)
    {
        Activate(CompanyScope.AllCompanies(CompanyB));
        var document = new TestWorkflowEntity { CompanyId = CompanyA };
        var message = new WorkflowEventMessage { Module = "HR", EntityType = document.EntityType, CompanyId = fromModuleRule };

        WorkflowDocumentCompany.ApplyOrRefuse(document, message, NullLogger.Instance);

        message.CompanyId.Should().Be(CompanyA);
    }

    private sealed class Rank : TestWorkflowEntity;

    private static InterceptorE2EHarness NewHarness(string module)
    {
        Activate(CompanyScope.Inactive);
        var harness = new InterceptorE2EHarness(Tenant, module);
        harness.DefinitionProvider.SetDefinition(Code, new PublishedWorkflowDefinition
        {
            IsActive = true,
            Definition = new WorkflowDefinition { Steps = [new WorkflowStep { StepCode = "STEP", Name = "STEP", Order = 1 }] }
        });
        return harness;
    }

    private static void Activate(CompanyScope scope) => new CompanyContext().SetScope(scope);

    private static EntityWorkflowConfig Config(bool create) => new()
    {
        EnableWorkflowForCreate = create,
        CreateWorkflowCode = create ? Code : null,
        EnableWorkflowForUpdate = !create,
        UpdateWorkflowRoutes = create
            ? []
            : [new WorkflowOperationRoute { Priority = 1, WorkflowCode = Code, SignificantFields = [nameof(TestWorkflowEntity.Amount)] }]
    };

    private static TestWorkflowEntity NewDocument(TestWorkflowEntity? document = null)
    {
        document ??= new TestWorkflowEntity();
        document.Title = "Initial";
        document.TenantId = Tenant;
        document.EnableWorkflowProcessing();
        return document;
    }

    private static async Task<TestWorkflowEntity> SeedAsync(
        InterceptorE2EHarness harness, string company, TestWorkflowEntity? document = null)
    {
        document = NewDocument(document);
        document.CompanyId = company;
        document.EnableWorkflowAfterSeeding();
        harness.Context.Add(document);
        await harness.Context.SaveChangesAsync();
        return document;
    }

    private static IQueryable<OutboxMessage> ApprovalRows(InterceptorE2EHarness harness) =>
        harness.Context.OutboxMessages.Where(m => m.EventType == WorkflowApprovalOutboxTemporalHandler.EventTypeName);

    private static async Task<ApprovalWorkflowInput> DeliverAsync(InterceptorE2EHarness harness) =>
        await DeliverAsync(await ApprovalRows(harness).SingleAsync());

    private static async Task<ApprovalWorkflowInput> DeliverAsync(OutboxMessage row)
    {
        var starter = new RecordingStarter();
        await using var services = new ServiceCollection()
            .AddSingleton<IWorkflowTriggerBridge>(
                new TemporalWorkflowTriggerBridge(starter, NullLogger<TemporalWorkflowTriggerBridge>.Instance))
            .BuildServiceProvider();
        var relay = new WorkflowApprovalOutboxTemporalHandler(
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<WorkflowApprovalOutboxTemporalHandler>.Instance);

        await relay.SendAsync(EventEnvelope.From(row));
        return starter.Input!;
    }

    private sealed class RecordingStarter : IApprovalWorkflowStarter
    {
        public ApprovalWorkflowInput? Input { get; private set; }

        public Task<ApprovalWorkflowStartResult> StartAsync(ApprovalWorkflowInput input, CancellationToken cancellationToken = default)
        {
            Input = input;
            return Task.FromResult(new ApprovalWorkflowStartResult { Started = true });
        }
    }
}
