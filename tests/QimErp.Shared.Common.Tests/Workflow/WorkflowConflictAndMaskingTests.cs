using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Events;
using QimErp.Shared.Common.Interceptors;
using QimErp.Shared.Common.Options;
using QimErp.Shared.Common.Outbox;
using QimErp.Shared.Common.Outbox.Transports;
using QimErp.Shared.Common.Services.Auth;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Services.TenantSetup;
using QimErp.Shared.Common.Services.Workflow;
using QimErp.Shared.Common.Services.Workflow.Temporal;
using QimErp.Shared.Common.Workflow;
using QimErp.Shared.Common.Workflow.Entities;
using QimErp.Shared.Common.Workflow.Enums;
using Xunit;

namespace QimErp.Shared.Common.Tests.Workflow;

public class WorkflowConflictAndMaskingTests
{
    private const string TenantId = "mask-tenant-id";
    private const string ModuleName = "CoreHR";

    private sealed class SensitiveCaseEntity : GuidWorkflowAuditableEntity,
        IWorkflowConflictExclusionProvider,
        IWorkflowSensitivePayloadMasker
    {
        public string Code { get; set; } = string.Empty;
        public string Stage { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string ConfidentialAllegation { get; set; } = string.Empty;
        public string SafeDisplayName { get; set; } = string.Empty;
        public List<Guid> ExcludedIds { get; set; } = [];

        public IReadOnlyCollection<Guid> GetExcludedApproverEmployeeIds() => ExcludedIds;

        public IReadOnlyDictionary<string, object?> GetSafeWorkflowEntityData() =>
            new Dictionary<string, object?>
            {
                ["Code"] = Code,
                ["Stage"] = Stage,
                ["IgnoredNull"] = null
            };

        public string GetSafeWorkflowDisplayName() => SafeDisplayName;
    }

    private sealed class SensitiveCaseDbContext(DbContextOptions<SensitiveCaseDbContext> options)
        : DbContext(options)
    {
        public DbSet<SensitiveCaseEntity> SensitiveCases => Set<SensitiveCaseEntity>();
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<SensitiveCaseEntity>(b =>
            {
                b.HasKey(x => x.Id);
                b.Ignore(x => x.CustomFields);
                b.Ignore(x => x.DomainEvents);
                b.Ignore(x => x.SafeDisplayName);
                b.Ignore(x => x.ExcludedIds);
            });
            modelBuilder.Entity<OutboxMessage>(b => b.HasKey(x => x.Id));
        }
    }

    [Fact]
    public void Snapshot_UsesOnlyMaskedFields_AndNeverFallsBackToReflectionDisplayName()
    {
        var options = new DbContextOptionsBuilder<SensitiveCaseDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new SensitiveCaseDbContext(options);

        var entity = new SensitiveCaseEntity
        {
            Code = "GRV-2026-001",
            Stage = "Investigation",
            Title = "Harassment allegation against Jane Doe",
            ConfidentialAllegation = "Strictly confidential witness notes",
            SafeDisplayName = "Case GRV-2026-001"
        };
        var entry = db.Add(entity);

        var data = WorkflowEntityChangeSnapshot.Capture(entry);
        data.Keys.Should().BeEquivalentTo(["code", "stage"]);
        data["code"].Should().Be("GRV-2026-001");
        data["stage"].Should().Be("Investigation");
        data.Values.Select(v => v.ToString()).Should().NotContain(s => s!.Contains("Harassment") || s.Contains("witness"));

        WorkflowEntityChangeSnapshot.GetDisplayName(entity).Should().Be("Case GRV-2026-001");

        entity.SafeDisplayName = "   ";
        WorkflowEntityChangeSnapshot.GetDisplayName(entity).Should().BeNull();
    }

    [Fact]
    public async Task SaveChanges_EmitsMaskedPayload_AndExcludedApproverIds_InOutbox()
    {
        var subjectId = Guid.NewGuid();
        var accusedId = Guid.NewGuid();

        var configCache = new FakeWorkflowConfigCacheService();
        configCache.SetConfig(
            ModuleName,
            new EntityWorkflowConfig { EnableWorkflowForCreate = true, CreateWorkflowCode = "GRV-WF" },
            nameof(SensitiveCaseEntity));

        var definitions = new FakeWorkflowDefinitionProvider(TenantId);
        definitions.SetDefinition("GRV-WF", new PublishedWorkflowDefinition
        {
            EntityType = nameof(SensitiveCaseEntity),
            WorkflowCode = "GRV-WF",
            IsActive = true,
            Definition = new WorkflowDefinition
            {
                Steps = [new WorkflowStep { Order = 1, StepCode = "HR_REVIEW", Name = "HR Review" }]
            }
        });

        var tenantContext = new TenantContext();
        tenantContext.SetTenant(TenantId);

        EfOutbox? boundOutbox = null;
        var outboxProxy = new DelegatingOutbox(() => boundOutbox!);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Workflow:Module"] = ModuleName })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUserService(TenantId));
        services.AddSingleton<ITenantContext>(tenantContext);
        services.AddSingleton<IWorkflowConfigCacheService>(configCache);
        services.AddSingleton<IWorkflowDefinitionProvider>(definitions);
        services.AddSingleton<ITenantModuleAccessService>(new FakeTenantModuleAccessService(true));
        services.AddSingleton<IWorkflowService, WorkflowService>();
        services.AddSingleton<IOutbox>(outboxProxy);
        services.Configure<OutboxOptions>(_ => { });
        services.Configure<SystemOptions>(o =>
        {
            o.DefaultUserId = "test-user";
            o.DefaultSystemEmail = "tester@qimerp.com";
            o.DefaultUserName = "Tester";
        });
        await using var sp = services.BuildServiceProvider();

        var interceptor = new AuditEntitySaveChangesInterceptor(
            sp.GetRequiredService<ICurrentUserService>(),
            NullLogger<AuditEntitySaveChangesInterceptor>.Instance,
            sp,
            config);

        var options = new DbContextOptionsBuilder<SensitiveCaseDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;

        await using var db = new SensitiveCaseDbContext(options);
        boundOutbox = new EfOutbox(db, new TransportRouting(sp.GetRequiredService<IOptions<OutboxOptions>>()), TimeProvider.System, OutboxOrigin.Deployed);

        var entity = new SensitiveCaseEntity
        {
            TenantId = TenantId,
            Code = "GRV-2026-042",
            Stage = "Submitted",
            Title = "Confidential whistleblower report",
            ConfidentialAllegation = "Private medical and disciplinary evidence",
            SafeDisplayName = "Grievance GRV-2026-042",
            ExcludedIds = [subjectId, accusedId, subjectId, Guid.Empty]
        };

        db.SensitiveCases.Add(entity);
        await db.SaveChangesAsync();

        var approvalRow = await db.OutboxMessages
            .SingleAsync(m => m.EventType == WorkflowApprovalOutboxTemporalHandler.EventTypeName);

        approvalRow.Payload.Should().NotContain("Confidential whistleblower");
        approvalRow.Payload.Should().NotContain("Private medical");

        var message = JsonSerializer.Deserialize<WorkflowEventMessage>(
            approvalRow.Payload,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        message.EntityName.Should().Be("Grievance GRV-2026-042");
        message.EntityData.Keys.Should().BeEquivalentTo(["code", "stage"]);
        message.ExcludedApproverEmployeeIds.Should().BeEquivalentTo([subjectId, accusedId]);

        var input = ApprovalWorkflowInput.From(message);
        input.EntityName.Should().Be("Grievance GRV-2026-042");
        input.ExcludedApproverEmployeeIds.Should().BeEquivalentTo([subjectId, accusedId]);

        var statusRow = await db.OutboxMessages
            .SingleAsync(m => m.EventType == nameof(WorkflowStatusChangedEvent));
        statusRow.Payload.Should().NotContain("Confidential whistleblower");
        statusRow.Payload.Should().NotContain("Private medical");
    }

    [Fact]
    public void ApprovalWorkflowInput_From_NormalizesEmptyExcludedApproverIdsToNull()
    {
        var input = ApprovalWorkflowInput.From(new WorkflowEventMessage
        {
            WorkflowId = "wf-1",
            ExcludedApproverEmployeeIds = [Guid.Empty]
        });

        input.ExcludedApproverEmployeeIds.Should().BeNull();
    }

    private sealed class DelegatingOutbox(Func<IOutbox> resolve) : IOutbox
    {
        public void Add(IDomainEvent domainEvent, Guid entityId, long entityVersion = 0) =>
            resolve().Add(domainEvent, entityId, entityVersion);

        public void Add(string eventType, string tenantId, Guid entityId, long entityVersion, object payload) =>
            resolve().Add(eventType, tenantId, entityId, entityVersion, payload);
    }
}
