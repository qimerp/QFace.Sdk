using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QimErp.Shared.Common.Database;
using QimErp.Shared.Common.Database.Configurations;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Extensions;
using QimErp.Shared.Common.Interceptors;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Tests.Workflow;
using Xunit;

namespace QimErp.Shared.Common.Tests.Database;

public class UnmarkedRow : BaseAuditableEntity<Guid>
{
    public string Name { get; set; } = string.Empty;
}

public class OwnedRow : BaseAuditableEntity<Guid>, ITenantOwnedEntity
{
    public string Name { get; set; } = string.Empty;
}

public class OwnedTenantWideRow : BaseAuditableEntity<Guid>, ITenantOwnedEntity, ITenantWideEntity
{
    public string Name { get; set; } = string.Empty;
}

public class OwnedCustomFilteredRow : BaseAuditableEntity<Guid>, ITenantOwnedEntity
{
    public string Name { get; set; } = string.Empty;
}

public class OwnedForeignSourcedRow : BaseAuditableEntity<Guid>, ITenantOwnedEntity
{
    public string Name { get; set; } = string.Empty;
}

public sealed class FixedTenantSource(string tenantId) : ITenantQueryFilterContext
{
    public string CurrentTenantId => tenantId;
}

public sealed class OwnedEmployee : EmployeeBase, ITenantOwnedEntity
{
    public OwnedEmployee() { }

    public OwnedEmployee(string code) : base(CreateId(), code, "First", "Last")
    {
    }
}

public sealed class OwnedEmployeeConfiguration : EmployeeBaseConfiguration<OwnedEmployee>;

public class UnmarkedRootRow : BaseAuditableEntity<Guid>
{
    public string Name { get; set; } = string.Empty;
}

public class OwnedDerivedRow : UnmarkedRootRow, ITenantOwnedEntity;

public sealed class TenantOwnedFilterDbContext(
    DbContextOptions<TenantOwnedFilterDbContext> options,
    ITenantContext tenantContext)
    : ApplicationDbContext<TenantOwnedFilterDbContext>(options, tenantContext)
{
    public DbSet<UnmarkedRow> UnmarkedRows => Set<UnmarkedRow>();
    public DbSet<OwnedRow> OwnedRows => Set<OwnedRow>();
    public DbSet<OwnedTenantWideRow> OwnedTenantWideRows => Set<OwnedTenantWideRow>();
    public DbSet<OwnedCustomFilteredRow> OwnedCustomFilteredRows => Set<OwnedCustomFilteredRow>();
    public DbSet<OwnedEmployee> OwnedEmployees => Set<OwnedEmployee>();
    public DbSet<OwnedForeignSourcedRow> OwnedForeignSourcedRows => Set<OwnedForeignSourcedRow>();

    private static readonly ITenantQueryFilterContext ForeignTenantSource = new FixedTenantSource("tenant-b");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ITenantQueryFilterContext tenant = this;

        modelBuilder.Entity<UnmarkedRow>().Ignore(e => e.CustomFields);
        modelBuilder.Entity<OwnedRow>().Ignore(e => e.CustomFields);
        modelBuilder.Entity<OwnedTenantWideRow>().Ignore(e => e.CustomFields);
        modelBuilder.Entity<OwnedCustomFilteredRow>().Ignore(e => e.CustomFields);
        modelBuilder.Entity<OwnedCustomFilteredRow>().HasQueryFilter(e =>
            e.DataStatus == DataState.Active && (e.IsGlobal || e.TenantId == tenant.CurrentTenantId));
        modelBuilder.ApplyConfiguration(new OwnedEmployeeConfiguration());

        modelBuilder.Entity<OwnedForeignSourcedRow>().Ignore(e => e.CustomFields);
        modelBuilder.Entity<OwnedForeignSourcedRow>().HasQueryFilter(e =>
            e.DataStatus != DataState.Deleted && e.TenantId == ForeignTenantSource.CurrentTenantId);
    }
}

public sealed class MisplacedTenantOwnedMarkerDbContext(
    DbContextOptions<MisplacedTenantOwnedMarkerDbContext> options,
    ITenantContext tenantContext)
    : ApplicationDbContext<MisplacedTenantOwnedMarkerDbContext>(options, tenantContext)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<UnmarkedRootRow>().Ignore(e => e.CustomFields);
        modelBuilder.Entity<OwnedDerivedRow>();
    }
}

public sealed class TenantOwnedQueryFilterTests : IDisposable
{
    private const string TenantA = "tenant-a";
    private const string TenantB = "tenant-b";

    private readonly ICompanyContext _companyContext = new CompanyContext();

    public void Dispose() => _companyContext.Clear();

    private static TenantOwnedFilterDbContext InMemory(string database, string tenantId = TenantA)
    {
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(tenantId);
        var options = new DbContextOptionsBuilder<TenantOwnedFilterDbContext>()
            .UseInMemoryDatabase(database)
            .Options;
        return new TenantOwnedFilterDbContext(options, tenantContext);
    }

    private static TenantOwnedFilterDbContext Npgsql()
    {
        var tenantContext = new TenantContext();
        tenantContext.SetTenant(TenantA);
        var options = new DbContextOptionsBuilder<TenantOwnedFilterDbContext>()
            .UseQimErpNpgsql("Host=localhost;Database=tenant_owned_tests;Username=none;Password=none")
            .Options;
        return new TenantOwnedFilterDbContext(options, tenantContext);
    }

    private static T Row<T>(string tenantId, string name, string companyId = "", bool global = false,
        bool active = true, bool deleted = false)
        where T : BaseAuditableEntity<Guid>, new()
    {
        var row = new T { Id = Guid.NewGuid(), TenantId = tenantId, CompanyId = companyId };
        typeof(T).GetProperty("Name")!.SetValue(row, name);
        if (global) row.EnableGlobal();
        if (deleted) row.MarkAsDeleted();
        else if (active) row.AsActive();
        return row;
    }

    private static async Task SeedAsync<T>(string database) where T : BaseAuditableEntity<Guid>, new()
    {
        await using var db = InMemory(database);
        db.Set<T>().AddRange(
            Row<T>(TenantA, "own"),
            Row<T>(TenantA, "own-null-status", active: false),
            Row<T>(TenantA, "own-deleted", deleted: true),
            Row<T>(TenantB, "other-tenant"),
            Row<T>(string.Empty, "global-blank-tenant", global: true),
            Row<T>(TenantB, "global-other-tenant", global: true));
        await db.SaveChangesAsync();
    }

    private static async Task<string[]> NamesAsync<T>(string database, string tenantId = TenantA)
        where T : BaseAuditableEntity<Guid>
    {
        await using var db = InMemory(database, tenantId);
        var rows = await db.Set<T>().ToListAsync();
        return rows.Select(r => (string)typeof(T).GetProperty("Name")!.GetValue(r)!).OrderBy(n => n).ToArray();
    }

    [Fact]
    public async Task Tenant_owned_type_excludes_other_tenants_and_global_rows()
    {
        var database = Guid.NewGuid().ToString();
        await SeedAsync<OwnedRow>(database);

        (await NamesAsync<OwnedRow>(database)).Should().Equal("own", "own-null-status");
    }

    [Fact]
    public async Task Unmarked_type_still_returns_global_rows()
    {
        var database = Guid.NewGuid().ToString();
        await SeedAsync<UnmarkedRow>(database);

        (await NamesAsync<UnmarkedRow>(database))
            .Should().Equal("global-blank-tenant", "global-other-tenant", "own", "own-null-status");
    }

    [Fact]
    public async Task Tenant_owned_tenant_wide_type_excludes_other_tenants_and_global_rows()
    {
        var database = Guid.NewGuid().ToString();
        await SeedAsync<OwnedTenantWideRow>(database);

        (await NamesAsync<OwnedTenantWideRow>(database)).Should().Equal("own", "own-null-status");
    }

    [Fact]
    public async Task Tenant_owned_custom_filter_keeps_its_own_predicate_and_drops_global_rows()
    {
        var database = Guid.NewGuid().ToString();
        await SeedAsync<OwnedCustomFilteredRow>(database);

        (await NamesAsync<OwnedCustomFilteredRow>(database)).Should().Equal("own");
    }

    [Fact]
    public async Task Tenant_owned_type_with_no_tenant_in_scope_returns_nothing()
    {
        var database = Guid.NewGuid().ToString();
        await SeedAsync<OwnedRow>(database);

        await using var db = InMemory(database, tenantId: string.Empty);
        (await db.OwnedRows.ToListAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Tenant_owned_type_keeps_the_company_clause()
    {
        var database = Guid.NewGuid().ToString();
        await using (var seed = InMemory(database))
        {
            seed.OwnedRows.AddRange(
                Row<OwnedRow>(TenantA, "company-a", companyId: "company-a"),
                Row<OwnedRow>(TenantA, "company-b", companyId: "company-b"),
                Row<OwnedRow>(TenantA, "shared"));
            await seed.SaveChangesAsync();
        }

        _companyContext.SetScope(CompanyScope.ForCompanies(["company-a"], "company-a"));

        (await NamesAsync<OwnedRow>(database)).Should().Equal("company-a", "shared");
    }

    [Fact]
    public async Task Tenant_owned_employee_excludes_other_tenants_and_global_rows()
    {
        var database = Guid.NewGuid().ToString();
        await using (var seed = InMemory(database))
        {
            var own = new OwnedEmployee("own") { TenantId = TenantA, CompanyId = "company-a" };
            var other = new OwnedEmployee("other") { TenantId = TenantB, CompanyId = "company-a" };
            var global = new OwnedEmployee("global") { TenantId = TenantB, CompanyId = "company-a" };
            global.EnableGlobal();
            seed.OwnedEmployees.AddRange(own, other, global);
            await seed.SaveChangesAsync();
        }

        await using var db = InMemory(database);
        (await db.OwnedEmployees.Select(e => e.Code).ToListAsync()).Should().Equal("own");
    }

    [Theory]
    [InlineData(typeof(OwnedRow), true)]
    [InlineData(typeof(OwnedTenantWideRow), false)]
    [InlineData(typeof(OwnedCustomFilteredRow), true)]
    [InlineData(typeof(OwnedEmployee), true)]
    public void Tenant_owned_filter_has_no_global_arm_and_requires_the_current_tenant(Type type, bool companyScoped)
    {
        using var db = Npgsql();

        var body = db.Model.FindEntityType(type)!.GetQueryFilter()!.Body.ToString();

        body.Should().NotContain("IsGlobal");
        body.Should().Contain("e.TenantId == ").And.Contain("CurrentTenantId");
        body.Should().Contain("DataStatus");
        body.Contains("AllowedCompanyIds").Should().Be(companyScoped);
    }

    [Fact]
    public void Tenant_owned_sql_is_a_plain_tenant_equality_and_unmarked_sql_keeps_the_global_arm()
    {
        using var db = Npgsql();

        var owned = Where(db.OwnedRows.ToQueryString());
        var unmarked = Where(db.UnmarkedRows.ToQueryString());

        owned.Should().Contain("\"TenantId\" = @__ef_filter__CurrentTenantId").And.NotContain("IsGlobal");
        owned.Should().Contain("\"DataStatus\" <> 'Deleted' OR").And.Contain("\"DataStatus\" IS NULL");
        unmarked.Should().Contain("\"IsGlobal\" OR");
    }

    [Fact]
    public void Tenant_value_read_from_the_db_context_is_not_duplicated()
    {
        using var db = Npgsql();

        var body = db.Model.FindEntityType(typeof(OwnedCustomFilteredRow))!.GetQueryFilter()!.Body.ToString();

        CountOccurrences(body, "e.TenantId == ").Should().Be(1);
    }

    [Fact]
    public void Tenant_value_from_another_source_gets_the_sdk_tenant_clause_appended()
    {
        using var db = Npgsql();

        var body = db.Model.FindEntityType(typeof(OwnedForeignSourcedRow))!.GetQueryFilter()!.Body.ToString();
        var sql = db.OwnedForeignSourcedRows.ToQueryString();

        CountOccurrences(body, "e.TenantId == ").Should().Be(2);
        body.Should().Contain("ForeignTenantSource.CurrentTenantId");
        CountOccurrences(Where(sql), "\"TenantId\" = ").Should().Be(2);
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0;
        for (var i = haystack.IndexOf(needle, StringComparison.Ordinal); i >= 0;
             i = haystack.IndexOf(needle, i + needle.Length, StringComparison.Ordinal))
            count++;
        return count;
    }

    [Fact]
    public void Marker_on_a_derived_type_without_the_root_fails_model_building()
    {
        var tenantContext = new TenantContext();
        var options = new DbContextOptionsBuilder<MisplacedTenantOwnedMarkerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var db = new MisplacedTenantOwnedMarkerDbContext(options, tenantContext);

        var act = () => db.Model;

        act.Should().Throw<InvalidOperationException>().WithMessage("*OwnedDerivedRow*ITenantOwnedEntity*");
    }

    [Fact]
    public async Task Saving_a_new_tenant_owned_row_as_global_throws()
    {
        await using var harness = new SaveHarness();
        harness.Db.OwnedRows.Add(Row<OwnedRow>(TenantA, "x", global: true));

        var act = () => harness.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*OwnedRow is tenant-owned*");
    }

    [Fact]
    public async Task Promoting_a_tenant_owned_row_to_global_throws()
    {
        await using var harness = new SaveHarness();
        var row = Row<OwnedRow>(TenantA, "x");
        harness.Db.OwnedRows.Add(row);
        await harness.Db.SaveChangesAsync();

        row.EnableGlobal();
        var act = () => harness.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*OwnedRow is tenant-owned*");
    }

    [Fact]
    public async Task Saving_an_unmarked_global_row_is_still_allowed()
    {
        await using var harness = new SaveHarness();
        harness.Db.UnmarkedRows.Add(Row<UnmarkedRow>(string.Empty, "x", global: true));

        var act = () => harness.Db.SaveChangesAsync();

        await act.Should().NotThrowAsync();
    }

    private static string Where(string sql) => sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..];

    private sealed class SaveHarness : IAsyncDisposable
    {
        private readonly ServiceProvider _services;

        public TenantOwnedFilterDbContext Db { get; }

        public SaveHarness()
        {
            _services = new ServiceCollection().AddLogging().BuildServiceProvider();
            var interceptor = new AuditEntitySaveChangesInterceptor(
                new FakeCurrentUserService(TenantA),
                NullLogger<AuditEntitySaveChangesInterceptor>.Instance,
                _services);
            var tenantContext = new TenantContext();
            tenantContext.SetTenant(TenantA);
            var options = new DbContextOptionsBuilder<TenantOwnedFilterDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .AddInterceptors(interceptor)
                .Options;
            Db = new TenantOwnedFilterDbContext(options, tenantContext);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _services.DisposeAsync();
        }
    }
}
