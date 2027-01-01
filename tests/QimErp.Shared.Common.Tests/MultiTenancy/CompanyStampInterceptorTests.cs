using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.ExceptionHandlers;
using QimErp.Shared.Common.Interceptors;
using QimErp.Shared.Common.Logging;
using QimErp.Shared.Common.Services;
using QimErp.Shared.Common.Services.Auth;
using QimErp.Shared.Common.Services.MultiTenancy;
using Xunit;

namespace QimErp.Shared.Common.Tests.MultiTenancy;

public sealed class CompanyStampInterceptorTests : IDisposable
{
    private const string Tenant = "019e31ec-comp-0000-0000-000000000001";
    private const string CompanyA = "company-a";
    private const string CompanyB = "company-b";
    private const string CompanyC = "company-c";

    private sealed class TenantWideRow : GuidAuditableEntity, ITenantWideEntity
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed class SharedCatalogRow : GuidAuditableEntity, ISharedCatalogEntity
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed class CompanyDbContext(DbContextOptions<CompanyDbContext> options) : DbContext(options)
    {
        public DbSet<EntityCodeConfig> Configs { get; set; } = null!;
        public DbSet<TenantWideRow> TenantWideRows { get; set; } = null!;
        public DbSet<SharedCatalogRow> SharedCatalogRows { get; set; } = null!;
        public DbSet<TenantPluginFlag> TenantPluginFlags { get; set; } = null!;
        public DbSet<AppSetting> Settings { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<EntityCodeConfig>().Ignore(e => e.CustomFields);
            modelBuilder.Entity<EntityCodeReservation>().Ignore(e => e.CustomFields);
            modelBuilder.Entity<TenantWideRow>().Ignore(e => e.CustomFields);
            modelBuilder.Entity<SharedCatalogRow>().Ignore(e => e.CustomFields);
            modelBuilder.Entity<TenantPluginFlag>().Ignore(e => e.CustomFields);
            modelBuilder.ApplyConfiguration(new QimErp.Shared.Common.Database.Configurations.AppSettingConfiguration());
            modelBuilder.Entity<AppSetting>().Ignore(e => e.CustomFields);
        }
    }

    private sealed class CapturingLogger : ILogger<AuditEntitySaveChangesInterceptor>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => new NoopScope();
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));

        private sealed class NoopScope : IDisposable
        {
            public void Dispose() { }
        }
    }

    private sealed class Harness : IDisposable
    {
        private readonly ServiceProvider _root;
        private readonly IServiceScope _scope;

        public CompanyDbContext Db { get; }
        public CapturingLogger Log { get; } = new();

        public Harness(bool withTenant = true, string? userId = null, bool anonymous = false)
        {
            var services = new ServiceCollection();
            services.AddHttpContextAccessor();
            services.AddScoped<AnonymousRequestContext>();
            services.AddScoped<UserContextService>();
            services.AddScoped<ICurrentUserService>(sp => sp.GetRequiredService<UserContextService>());
            services.AddScoped<ITenantContext, TenantContext>();
            services.AddLogging();

            _root = services.BuildServiceProvider();
            _scope = _root.CreateScope();
            var sp = _scope.ServiceProvider;

            var userService = sp.GetRequiredService<UserContextService>();
            if (withTenant)
            {
                userService.SetContext(Tenant, "tester@qimerp.com", userId: userId);
                sp.GetRequiredService<ITenantContext>().SetTenant(Tenant);
            }
            else
            {
                userService.ClearContext();
            }

            if (anonymous)
                sp.GetRequiredService<AnonymousRequestContext>().MarkAnonymous();

            var interceptor = new AuditEntitySaveChangesInterceptor(userService, Log, sp);

            Db = new CompanyDbContext(new DbContextOptionsBuilder<CompanyDbContext>()
                .UseInMemoryDatabase($"company-{Guid.NewGuid()}")
                .AddInterceptors(interceptor)
                .Options);
        }

        public void Dispose()
        {
            Db.Dispose();
            _scope.Dispose();
            _root.Dispose();
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(CompanyA)]
    public async Task TenantOnlySetting_IsSharedAcrossTenantWideCompanySelections(string? active)
    {
        using var harness = new Harness();
        var scope = CompanyScope.AllCompanies(active);
        SetScope(scope);
        var setting = AppSetting.Create("integration", "encrypted", "Microsoft365");
        setting.WithScope(AppSettingScope.TenantOnly);
        harness.Db.Settings.Add(setting);

        await harness.Db.SaveChangesAsync();

        setting.CompanyId.Should().BeEmpty();
        setting.TenantId.Should().Be(Tenant);
        setting.IsGlobal.Should().BeFalse();
        CompanyContext.CurrentScope.Should().BeSameAs(scope);
        setting.UpdateValue("updated");
        await harness.Db.SaveChangesAsync();
        setting.CompanyId.Should().BeEmpty();
    }

    [Theory]
    [InlineData("add", null)]
    [InlineData("update", null)]
    [InlineData("delete", null)]
    [InlineData("demote", null)]
    [InlineData("add", CompanyA)]
    [InlineData("update", CompanyA)]
    [InlineData("delete", CompanyA)]
    [InlineData("demote", CompanyA)]
    public async Task TenantOnlySetting_RejectsRestrictedCompanyWriter(string operation, string? active)
    {
        using var harness = new Harness();
        SetScope(CompanyScope.Inactive);
        var setting = AppSetting.Create("integration", "encrypted", "Microsoft365");
        setting.WithScope(AppSettingScope.TenantOnly);
        harness.Db.Settings.Add(setting);
        if (operation != "add")
            await harness.Db.SaveChangesAsync();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], active));
        if (operation == "update") setting.UpdateValue("changed");
        if (operation == "delete") harness.Db.Settings.Remove(setting);
        if (operation == "demote") setting.WithScope(AppSettingScope.CompanyOverridable);

        var save = () => harness.Db.SaveChangesAsync();

        await save.Should().ThrowAsync<AppSettingScopeViolationException>();
    }

    [Fact]
    public async Task TenantOnlySetting_RejectsCompanyOwnedRecord()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(CompanyA));
        var setting = AppSetting.Create("integration", "encrypted", "Microsoft365");
        setting.WithScope(AppSettingScope.TenantOnly).WithCompanyId(CompanyA);
        harness.Db.Settings.Add(setting);

        var save = () => harness.Db.SaveChangesAsync();

        await save.Should().ThrowAsync<AppSettingScopeViolationException>();
    }

    [Fact]
    public async Task TenantOnlySetting_RejectsGlobalRecord()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(null));
        var setting = AppSetting.Create("integration", "encrypted", "Microsoft365");
        setting.WithScope(AppSettingScope.TenantOnly);
        setting.EnableGlobal();
        harness.Db.Settings.Add(setting);

        var save = () => harness.Db.SaveChangesAsync();

        await save.Should().ThrowAsync<AppSettingScopeViolationException>();
    }

    [Fact]
    public async Task CompanyOverridableSetting_PreservesActiveCompanyStamp()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));
        var setting = AppSetting.Create("company.setting", "value", "Company");
        harness.Db.Settings.Add(setting);

        await harness.Db.SaveChangesAsync();

        setting.CompanyId.Should().Be(CompanyA);
        setting.Scope.Should().Be(AppSettingScope.CompanyOverridable);
    }

    private static void SetScope(CompanyScope scope) => new CompanyContext().SetScope(scope);

    public void Dispose() => new CompanyContext().Clear();

    public static TheoryData<string, CompanyScope> WriteTargetShapes => new()
    {
        { "inactive", CompanyScope.Inactive },
        { "one company, none active", CompanyScope.ForCompanies([CompanyA], null) },
        { "two companies, B active", CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyB) },
        { "all companies, A active", CompanyScope.AllCompanies(CompanyA) },
    };

    [Theory(DisplayName = "The stamped company equals CompanyScope.EffectiveCompanyId across scope shapes")]
    [MemberData(nameof(WriteTargetShapes))]
    public async Task StampedCompany_EqualsEffectiveCompanyId(string _, CompanyScope scope)
    {
        using var harness = new Harness();
        SetScope(scope);

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();

        row.CompanyId.Should().Be(scope.EffectiveCompanyId);
    }

    [Fact(DisplayName = "Active company is the write target")]
    public async Task ActiveCompany_IsStamped()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();

        row.CompanyId.Should().Be(CompanyA);
    }

    [Fact(DisplayName = "A single real company in scope is inferred without a header")]
    public async Task SingleCompanyInScope_IsInferred()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA], active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();

        row.CompanyId.Should().Be(CompanyA);
    }

    [Fact(DisplayName = "Ambiguous multi-company scope throws and names the entity type")]
    public async Task AmbiguousScope_Throws()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], active: null));

        harness.Db.Configs.Add(EntityCodeConfig.Create(string.Empty, "Invoice"));

        var act = async () => await harness.Db.SaveChangesAsync();

        var thrown = await act.Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Message.Should().Contain(nameof(EntityCodeConfig))
            .And.Contain("X-Company-Id")
            .And.Contain("WithCompanyId")
            .And.Contain("AsTenantShared")
            .And.Contain("CompanyStampScope.Enter");
    }

    [Fact(DisplayName = "MultiCompanyEnabled=false stamps \"\" and never throws")]
    public async Task FlagOff_StampsShared_NeverThrows()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.Inactive);

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().NotThrowAsync();
        row.CompanyId.Should().BeEmpty();
    }

    [Fact(DisplayName = "ITenantWideEntity is never company-stamped")]
    public async Task TenantWideEntity_IsNeverStamped()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));

        var row = new TenantWideRow { Name = "Currency" };
        harness.Db.TenantWideRows.Add(row);
        await harness.Db.SaveChangesAsync();

        row.CompanyId.Should().BeEmpty();
    }

    [Fact(DisplayName = "TenantPluginFlag (ITenantWideEntity) is never company-stamped")]
    public async Task TenantPluginFlag_IsNeverStamped()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));

        var flag = TenantPluginFlag.Create(Tenant, "gh-ipss-export");
        harness.Db.TenantPluginFlags.Add(flag);
        await harness.Db.SaveChangesAsync();

        flag.CompanyId.Should().BeEmpty();
    }

    [Fact(DisplayName = "CompanyStampScope.Enter supplies the write target when no company is active")]
    public async Task CompanyStampScope_Enter_Overrides()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);

        using (CompanyStampScope.Enter(CompanyB))
        {
            await harness.Db.SaveChangesAsync();
        }

        row.CompanyId.Should().Be(CompanyB);
    }

    [Fact(DisplayName = "CompanyStampScope.EnterShared stamps \"\"")]
    public async Task CompanyStampScope_EnterShared_StampsShared()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);

        using (CompanyStampScope.EnterShared())
        {
            await harness.Db.SaveChangesAsync();
        }

        row.CompanyId.Should().BeEmpty();
    }

    [Fact(DisplayName = "BulkSeedScope stamps \"\" and logs a warning instead of throwing")]
    public async Task BulkSeedScope_StampsShared_WithWarning()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);

        using (BulkSeedScope.Enter())
        {
            await harness.Db.SaveChangesAsync();
        }

        row.CompanyId.Should().BeEmpty();
        harness.Log.Entries.Should().Contain(e =>
            e.Level == LogLevel.Warning && e.Message.Contains("BulkSeedScope active with no company write target"));
    }

    [Fact(DisplayName = "Guard throws when the ORIGINAL company is outside scope")]
    public async Task Guard_Throws_When_OriginalCompany_OutOfScope()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyB));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();
        row.CompanyId.Should().Be(CompanyB);

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));

        // The IgnoreQueryFilters() re-stamp: CurrentValue looks legitimate, OriginalValue does not.
        row.CompanyId = CompanyA;

        var act = async () => await harness.Db.SaveChangesAsync();
        await act.Should().ThrowAsync<CrossCompanyWriteException>();
    }

    [Fact(DisplayName = "Guard allows an in-scope company move and logs a warning")]
    public async Task Guard_Allows_InScope_Move()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();

        row.CompanyId = CompanyB;

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().NotThrowAsync();
        harness.Log.Entries.Should().Contain(e =>
            e.Level == LogLevel.Warning && e.Message.Contains("Cross-company move"));
    }

    [Theory(DisplayName = "The cross-company move warning names the user only outside an anonymous request")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Guard_Move_Warning_Honours_AnonymousRequest(bool anonymous)
    {
        using var harness = new Harness(userId: "user-7f3a91", anonymous: anonymous);
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();
        row.CompanyId = CompanyB;
        await harness.Db.SaveChangesAsync();

        var warning = harness.Log.Entries.Single(e => e.Message.Contains("Cross-company move"));
        if (anonymous)
            warning.Message.Should().NotContain("user-7f3a91");
        else
            warning.Message.Should().Contain("user-7f3a91");
    }

    [Fact(DisplayName = "Synchronous SaveChanges stamps tenant and company identically to the async path")]
    public void SyncSaveChanges_StampsTenantAndCompany()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        harness.Db.SaveChanges();

        row.TenantId.Should().Be(Tenant);
        row.CompanyId.Should().Be(CompanyA);
    }

    [Fact(DisplayName = "Synchronous SaveChanges runs the cross-company guard")]
    public void SyncSaveChanges_RunsGuard()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyB));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        harness.Db.SaveChanges();

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));
        harness.Db.Entry(row).State = EntityState.Modified;

        var act = () => harness.Db.SaveChanges();
        act.Should().Throw<CrossCompanyWriteException>();
    }

    [Fact(DisplayName = "Editing a tenant-shared row never stamps it with the active company")]
    public async Task Modified_TenantSharedRow_IsNotStamped()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        using (CompanyStampScope.EnterShared())
        {
            await harness.Db.SaveChangesAsync();
        }

        row.CompanyId.Should().BeEmpty();

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));
        harness.Db.Entry(row).State = EntityState.Modified;
        await harness.Db.SaveChangesAsync();

        row.CompanyId.Should().BeEmpty();
        harness.Log.Entries.Should().NotContain(e => e.Message.Contains("Cross-company move"));
    }

    [Fact(DisplayName = "A tenant-shared row edited under one company stays writable from another")]
    public async Task Modified_TenantSharedRow_StaysWritable_FromAnotherCompany()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        using (CompanyStampScope.EnterShared())
        {
            await harness.Db.SaveChangesAsync();
        }

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));
        harness.Db.Entry(row).State = EntityState.Modified;
        await harness.Db.SaveChangesAsync();

        SetScope(CompanyScope.ForCompanies([CompanyB], CompanyB));
        harness.Db.Entry(row).State = EntityState.Modified;

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().NotThrowAsync();
        row.CompanyId.Should().BeEmpty();
    }

    [Fact(DisplayName = "An added row is still stamped when batched with a modified tenant-shared row")]
    public async Task Added_IsStillStamped_WhenBatchedWithModifiedSharedRow()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var shared = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(shared);
        using (CompanyStampScope.EnterShared())
        {
            await harness.Db.SaveChangesAsync();
        }

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));
        harness.Db.Entry(shared).State = EntityState.Modified;

        var added = EntityCodeConfig.Create(string.Empty, "Receipt");
        harness.Db.Configs.Add(added);

        await harness.Db.SaveChangesAsync();

        shared.CompanyId.Should().BeEmpty();
        added.CompanyId.Should().Be(CompanyA);
    }

    // ── Write-side authorization guard ────────────────────────────────────────

    [Fact(DisplayName = "An added row stamped with an out-of-scope company is rejected")]
    public async Task Added_WithOutOfScopeCompany_Throws()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        row.WithCompanyId(CompanyC);
        harness.Db.Configs.Add(row);

        var act = async () => await harness.Db.SaveChangesAsync();

        var thrown = await act.Should().ThrowAsync<CrossCompanyWriteException>();
        thrown.Which.Message.Should().Contain("outside the current company scope");
    }

    [Fact(DisplayName = "An out-of-scope sibling company is not propagated across the batch")]
    public async Task Added_SiblingInference_CannotEscapeScope()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], active: null));

        var sibling = EntityCodeConfig.Create(string.Empty, "Invoice");
        sibling.WithCompanyId(CompanyC);
        harness.Db.Configs.Add(sibling);
        harness.Db.Configs.Add(EntityCodeConfig.Create(string.Empty, "Receipt"));

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<CrossCompanyWriteException>();
    }

    [Fact(DisplayName = "A tenant-shared row cannot be moved into an out-of-scope company")]
    public async Task Modified_SharedRow_MovedOutOfScope_Throws()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        using (CompanyStampScope.EnterShared())
        {
            await harness.Db.SaveChangesAsync();
        }

        row.CompanyId.Should().BeEmpty();

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));
        row.CompanyId = CompanyC;

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<CrossCompanyWriteException>();
    }

    [Fact(DisplayName = "Promoting a modified row to global is rejected")]
    public async Task Modified_PromotedToGlobal_Throws()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();
        row.CompanyId.Should().Be(CompanyA);

        row.EnableGlobal();

        var act = async () => await harness.Db.SaveChangesAsync();

        var thrown = await act.Should().ThrowAsync<CrossCompanyWriteException>();
        thrown.Which.Message.Should().Contain("global");
    }

    [Fact(DisplayName = "EnableGlobal on an out-of-scope row does not bypass the guard")]
    public async Task Modified_GlobalFlag_DoesNotBypassOutOfScopeGuard()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyB));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();
        row.CompanyId.Should().Be(CompanyB);

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));
        row.EnableGlobal();

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<CrossCompanyWriteException>();
    }

    [Fact(DisplayName = "A row that was already global stays outside the company guard")]
    public async Task Modified_AlreadyGlobalRow_IsSkipped()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(Tenant, "Invoice");
        row.EnableGlobal();
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();

        SetScope(CompanyScope.ForCompanies([CompanyC], CompanyC));
        harness.Db.Entry(row).State = EntityState.Modified;

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact(DisplayName = "Widening a company-owned row to tenant-shared is rejected")]
    public async Task Modified_WidenedToTenantShared_Throws()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyA));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        await harness.Db.SaveChangesAsync();
        row.CompanyId.Should().Be(CompanyA);

        row.AsTenantShared();

        var act = async () => await harness.Db.SaveChangesAsync();

        var thrown = await act.Should().ThrowAsync<CrossCompanyWriteException>();
        thrown.Which.Message.Should().Contain("AsTenantShared")
            .And.Contain("CompanyStampScope.EnterShared");
    }

    [Fact(DisplayName = "ForCompanies drops an active company outside the allowed set")]
    public void ForCompanies_DropsActiveOutsideAllowedSet()
    {
        var scope = CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyC);

        scope.ActiveCompanyId.Should().BeNull();
        scope.AllowedCompanyIds.Should().BeEquivalentTo([string.Empty, CompanyA, CompanyB]);
    }

    [Fact(DisplayName = "An active company outside the allowed set is never used as the write target")]
    public async Task ActiveCompanyOutsideAllowedSet_IsNotStamped()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], CompanyC));

        harness.Db.Configs.Add(EntityCodeConfig.Create(string.Empty, "Invoice"));

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "A tenant-shared row edited under a multi-company scope with no active company is untouched")]
    public async Task Modified_TenantSharedRow_UnderMultiCompanyScope_NoActive()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(active: null));

        var row = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(row);
        using (CompanyStampScope.EnterShared())
        {
            await harness.Db.SaveChangesAsync();
        }

        SetScope(CompanyScope.ForCompanies([CompanyA, CompanyB], active: null));
        harness.Db.Entry(row).State = EntityState.Modified;

        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().NotThrowAsync();
        row.CompanyId.Should().BeEmpty();
    }

    [Fact(DisplayName = "ISharedCatalogEntity defaults to shared for tenant-wide writers, allows shared edits, and preserves explicit company")]
    public async Task SharedCatalogEntity_TenantWideWriter_DefaultsToShared_AndPreservesExplicitCompany()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(CompanyA));

        var shared = new SharedCatalogRow { Name = "DefaultCatalog" };
        var companySpecific = new SharedCatalogRow { Name = "CompanyACatalog" };
        companySpecific.WithCompanyId(CompanyA);
        harness.Db.SharedCatalogRows.AddRange(shared, companySpecific);
        await harness.Db.SaveChangesAsync();

        shared.CompanyId.Should().BeEmpty();
        companySpecific.CompanyId.Should().Be(CompanyA);

        shared.Name = "DefaultCatalogUpdated";
        await harness.Db.SaveChangesAsync();
        shared.CompanyId.Should().BeEmpty();

        var owner = EntityCodeConfig.Create(string.Empty, "Invoice");
        harness.Db.Configs.Add(owner);
        await harness.Db.SaveChangesAsync();

        var overridden = new SharedCatalogRow { Name = "PriorityScopedCatalog" };
        harness.Db.SharedCatalogRows.Add(overridden);
        using (CompanyStampScope.EnterCompanyOf(owner))
        {
            await harness.Db.SaveChangesAsync();
        }

        overridden.CompanyId.Should().Be(CompanyA);
    }

    [Theory(DisplayName = "Restricted company writer cannot modify, delete, or narrow a tenant-shared ISharedCatalogEntity")]
    [InlineData("modify")]
    [InlineData("delete")]
    [InlineData("narrow")]
    public async Task SharedCatalogEntity_RestrictedWriter_CannotMutateSharedRow(string operation)
    {
        using var harness = new Harness();
        SetScope(CompanyScope.AllCompanies(CompanyA));

        var shared = new SharedCatalogRow { Name = "SharedCatalog" };
        harness.Db.SharedCatalogRows.Add(shared);
        await harness.Db.SaveChangesAsync();
        shared.CompanyId.Should().BeEmpty();

        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));

        if (operation == "modify") shared.Name = "Tampered";
        if (operation == "delete") harness.Db.SharedCatalogRows.Remove(shared);
        if (operation == "narrow") shared.WithCompanyId(CompanyA);

        var act = async () => await harness.Db.SaveChangesAsync();
        await act.Should().ThrowAsync<CrossCompanyWriteException>();
    }

    [Fact(DisplayName = "Restricted company writer stamps own company on blank ISharedCatalogEntity and cannot write to another company")]
    public async Task SharedCatalogEntity_RestrictedWriter_StampsOwnCompany_AndRejectsOtherCompany()
    {
        using var harness = new Harness();
        SetScope(CompanyScope.ForCompanies([CompanyA], CompanyA));

        var blank = new SharedCatalogRow { Name = "CompanyACatalog" };
        harness.Db.SharedCatalogRows.Add(blank);
        await harness.Db.SaveChangesAsync();

        blank.CompanyId.Should().Be(CompanyA);

        var unauthorized = new SharedCatalogRow { Name = "CompanyBCatalog" };
        unauthorized.WithCompanyId(CompanyB);
        harness.Db.SharedCatalogRows.Add(unauthorized);

        var act = async () => await harness.Db.SaveChangesAsync();
        await act.Should().ThrowAsync<CrossCompanyWriteException>();
    }

    [Fact(DisplayName = "Synchronous SaveChanges throws when no TenantId can be resolved")]
    public void SyncSaveChanges_WithoutTenant_Throws()
    {
        using var harness = new Harness(withTenant: false);
        SetScope(CompanyScope.Inactive);

        harness.Db.Configs.Add(EntityCodeConfig.Create(string.Empty, "Invoice"));

        var act = () => harness.Db.SaveChanges();

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*TenantId is missing*");
    }
}
