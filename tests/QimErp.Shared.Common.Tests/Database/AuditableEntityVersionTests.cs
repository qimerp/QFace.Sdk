using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QimErp.Shared.Common.Database;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Interceptors;
using QimErp.Shared.Common.Services;
using QimErp.Shared.Common.Services.Auth;
using QimErp.Shared.Common.Services.MultiTenancy;
using Xunit;

namespace QimErp.Shared.Common.Tests.Database;

public sealed class AuditableEntityVersionTests
{
    private const string Tenant = "019e31ec-ver-0000-0000-000000000001";

    private sealed class VersionTestDbContext(
        DbContextOptions<VersionTestDbContext> options,
        ITenantContext tenantContext)
        : ApplicationDbContext<VersionTestDbContext>(options, tenantContext)
    {
    }

    private sealed class Harness : IDisposable
    {
        private readonly ServiceProvider _root;
        private readonly IServiceScope _scope;

        public VersionTestDbContext Db { get; }
        public UserContextService UserSvc { get; }

        public Harness(string? dbName = null)
        {
            var services = new ServiceCollection();
            services.AddHttpContextAccessor();
            services.AddScoped<UserContextService>();
            services.AddScoped<ICurrentUserService>(sp => sp.GetRequiredService<UserContextService>());
            services.AddScoped<ITenantContext, TenantContext>();
            services.AddLogging();
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
            services.AddScoped<AuditEntitySaveChangesInterceptor>();

            _root = services.BuildServiceProvider();
            _scope = _root.CreateScope();
            var sp = _scope.ServiceProvider;

            UserSvc = sp.GetRequiredService<UserContextService>();
            UserSvc.SetContext(Tenant, "tester@qimerp.com", "Test User");
            sp.GetRequiredService<ITenantContext>().SetTenant(Tenant);

            var interceptor = sp.GetRequiredService<AuditEntitySaveChangesInterceptor>();
            var opts = new DbContextOptionsBuilder<VersionTestDbContext>()
                .UseInMemoryDatabase(dbName ?? $"version-{Guid.NewGuid()}")
                .AddInterceptors(interceptor)
                .Options;

            Db = new VersionTestDbContext(opts, sp.GetRequiredService<ITenantContext>());
        }

        public void Dispose()
        {
            Db.Dispose();
            _scope.Dispose();
            _root.Dispose();
        }
    }

    [Fact]
    public async Task Insert_auditable_entity_Version_is_1()
    {
        using var harness = new Harness();

        var entity = EntityCodeConfig.Create(Tenant, "Employee", prefix: "EMP");
        harness.Db.EntityCodeConfigs.Add(entity);
        await harness.Db.SaveChangesAsync();

        entity.Version.Should().Be(1);
    }

    [Fact]
    public async Task Update_auditable_entity_increments_Version()
    {
        using var harness = new Harness();

        var entity = EntityCodeConfig.Create(Tenant, "Employee", prefix: "EMP");
        harness.Db.EntityCodeConfigs.Add(entity);
        await harness.Db.SaveChangesAsync();

        entity.UpdateFormat("EMP", "-", true, 5);
        await harness.Db.SaveChangesAsync();

        entity.Version.Should().Be(2);
    }

    [Fact]
    public async Task Stale_Version_throws_DbUpdateConcurrencyException()
    {
        var dbName = $"version-concurrency-{Guid.NewGuid()}";

        Guid id;
        using (var harness = new Harness(dbName))
        {
            var entity = EntityCodeConfig.Create(Tenant, "Employee", prefix: "EMP");
            harness.Db.EntityCodeConfigs.Add(entity);
            await harness.Db.SaveChangesAsync();
            id = entity.Id;
        }

        using var writerA = new Harness(dbName);
        using var writerB = new Harness(dbName);

        var a = await writerA.Db.EntityCodeConfigs.SingleAsync(e => e.Id == id);
        var b = await writerB.Db.EntityCodeConfigs.SingleAsync(e => e.Id == id);

        a.UpdateFormat("EMP", "-", true, 6);
        await writerA.Db.SaveChangesAsync();

        b.UpdateFormat("EMP", "-", true, 7);
        var act = async () => await writerB.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task BulkSeedScope_stamps_audit_and_keeps_Version_1_on_insert()
    {
        using var harness = new Harness();

        using (BulkSeedScope.Enter())
        {
            var entity = EntityCodeConfig.Create(Tenant, "Employee", prefix: "EMP");
            harness.Db.EntityCodeConfigs.Add(entity);
            await harness.Db.SaveChangesAsync();

            entity.Version.Should().Be(1);
            entity.CreatedByUserId.Should().NotBeNullOrWhiteSpace();
            entity.CreatedByEmail.Should().Be("tester@qimerp.com");
        }
    }

    /// <summary>
    /// Reproduces the InventoryOnHand/Requisition shape: long AuditableEntity.Version plus a
    /// separate uint row-version property. Interceptor must increment only the long Version.
    /// </summary>
    private sealed class RowVersionEntity : GuidAuditableEntity
    {
        public string Name { get; set; } = string.Empty;
        public uint RowVersion { get; private set; }
    }

    /// <summary>
    /// Legacy shape: uint Version hides AuditableEntity.Version and is mapped as a row-version.
    /// Interceptor must skip increment (ClrType is not long).
    /// </summary>
    private sealed class UIntVersionEntity : GuidAuditableEntity
    {
        public string Name { get; set; } = string.Empty;
        public new uint Version { get; private set; }
    }

    private sealed class OwnedMoney
    {
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "GHS";

        public OwnedMoney() { }

        public OwnedMoney(decimal amount, string currency)
        {
            Amount = amount;
            Currency = currency;
        }
    }

    private sealed class OwnedDetails
    {
        public string Label { get; set; } = string.Empty;
        public OwnedMoney Limit { get; set; } = new(0m, "GHS");
    }

    private sealed class OwnedAllocation
    {
        public string Code { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    private sealed class OwnedValueObjectEntity : GuidAuditableEntity
    {
        public string AccountName { get; set; } = string.Empty;
        public OwnedMoney CurrentBalance { get; set; } = new(0m, "GHS");
        public OwnedMoney? OptionalLimit { get; set; }
        public OwnedDetails Details { get; set; } = new();
        public List<OwnedAllocation> Allocations { get; set; } = [];
    }

    private sealed class VersionEdgeDbContext : DbContext
    {
        public VersionEdgeDbContext(DbContextOptions<VersionEdgeDbContext> options) : base(options) { }

        public DbSet<RowVersionEntity> RowVersionEntities => Set<RowVersionEntity>();
        public DbSet<UIntVersionEntity> UIntVersionEntities => Set<UIntVersionEntity>();
        public DbSet<OwnedValueObjectEntity> OwnedValueObjectEntities => Set<OwnedValueObjectEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<RowVersionEntity>(b =>
            {
                b.Property(e => e.Version)
                    .IsRequired()
                    .HasDefaultValue(1L)
                    .IsConcurrencyToken();
                b.Property(e => e.RowVersion).IsRowVersion();
                b.Ignore(e => e.CustomFields);
            });

            modelBuilder.Entity<UIntVersionEntity>(b =>
            {
                b.Property(e => e.Version).IsRowVersion();
                b.Ignore(e => e.CustomFields);
            });

            modelBuilder.Entity<OwnedValueObjectEntity>(b =>
            {
                b.Property(e => e.Version)
                    .IsRequired()
                    .HasDefaultValue(1L)
                    .IsConcurrencyToken();
                b.Ignore(e => e.CustomFields);
                b.OwnsOne(e => e.CurrentBalance);
                b.OwnsOne(e => e.OptionalLimit);
                b.OwnsOne(e => e.Details, d => d.OwnsOne(x => x.Limit));
                b.OwnsMany(e => e.Allocations);
            });
        }
    }

    private sealed class VersionEdgeHarness : IDisposable
    {
        private readonly ServiceProvider _root;
        private readonly IServiceScope _scope;

        public VersionEdgeDbContext Db { get; }

        public VersionEdgeHarness(string? dbName = null, ConsumerAuditInterceptor? consumerInterceptor = null)
        {
            var services = new ServiceCollection();
            services.AddHttpContextAccessor();
            services.AddScoped<UserContextService>();
            services.AddScoped<ICurrentUserService>(sp => sp.GetRequiredService<UserContextService>());
            services.AddScoped<ITenantContext, TenantContext>();
            services.AddLogging();
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
            services.AddScoped<AuditEntitySaveChangesInterceptor>();

            _root = services.BuildServiceProvider();
            _scope = _root.CreateScope();
            var sp = _scope.ServiceProvider;

            var userSvc = sp.GetRequiredService<UserContextService>();
            userSvc.SetContext(Tenant, "tester@qimerp.com", "Test User");
            sp.GetRequiredService<ITenantContext>().SetTenant(Tenant);

            var optsBuilder = new DbContextOptionsBuilder<VersionEdgeDbContext>()
                .UseInMemoryDatabase(dbName ?? $"version-edge-{Guid.NewGuid()}");

            if (consumerInterceptor is not null)
                optsBuilder.AddInterceptors(consumerInterceptor);
            else
                optsBuilder.AddInterceptors(sp.GetRequiredService<AuditEntitySaveChangesInterceptor>());

            Db = new VersionEdgeDbContext(optsBuilder.Options);
        }

        public void Dispose()
        {
            Db.Dispose();
            _scope.Dispose();
            _root.Dispose();
        }
    }

    [Fact]
    public async Task Update_with_RowVersion_still_increments_long_Version()
    {
        using var harness = new VersionEdgeHarness();

        var entity = new RowVersionEntity { Name = "stock" };
        entity.WithTenantId(Tenant).AsActive();
        harness.Db.RowVersionEntities.Add(entity);
        await harness.Db.SaveChangesAsync();

        entity.Version.Should().Be(1);

        entity.Name = "stock-updated";
        await harness.Db.SaveChangesAsync();

        entity.Version.Should().Be(2);
    }

    [Fact]
    public async Task Update_with_uint_Version_rowversion_does_not_throw()
    {
        using var harness = new VersionEdgeHarness();

        var entity = new UIntVersionEntity { Name = "req" };
        entity.WithTenantId(Tenant).AsActive();
        harness.Db.UIntVersionEntities.Add(entity);
        await harness.Db.SaveChangesAsync();

        entity.Name = "req-updated";
        var act = async () => await harness.Db.SaveChangesAsync();

        await act.Should().NotThrowAsync(
            "interceptor must skip increment when Version ClrType is uint (row-version / shadow)");
    }

    [Fact]
    public async Task Mutating_only_owned_value_object_increments_Version_and_stamps_LastModified()
    {
        var dbName = $"owned-vo-mutate-{Guid.NewGuid()}";
        Guid id;
        DateTime? initialModified;

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Main Cash",
                CurrentBalance = new OwnedMoney(100m, "GHS"),
                Details = new OwnedDetails { Label = "Primary", Limit = new OwnedMoney(500m, "GHS") }
            };
            entity.WithTenantId(Tenant).AsActive();
            harness.Db.OwnedValueObjectEntities.Add(entity);
            await harness.Db.SaveChangesAsync();

            id = entity.Id;
            initialModified = entity.LastModified;
            initialModified.Should().NotBeNull();
            entity.Version.Should().Be(1);
        }

        await Task.Delay(15);

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var loaded = await harness.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            loaded.CurrentBalance = new OwnedMoney(250m, "GHS");
            await harness.Db.SaveChangesAsync();

            loaded.Version.Should().Be(2);
            loaded.LastModified.Should().BeAfter(initialModified!.Value);
        }

        using (var verify = new VersionEdgeHarness(dbName))
        {
            var persisted = await verify.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            persisted.Version.Should().Be(2);
            persisted.CurrentBalance.Amount.Should().Be(250m);
            persisted.LastModified.Should().BeAfter(initialModified!.Value);
        }
    }

    [Fact]
    public async Task Mutating_only_owned_value_object_scalar_in_place_increments_Version()
    {
        var dbName = $"owned-vo-inplace-{Guid.NewGuid()}";
        Guid id;

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Petty Cash",
                CurrentBalance = new OwnedMoney(50m, "GHS")
            };
            entity.WithTenantId(Tenant).AsActive();
            harness.Db.OwnedValueObjectEntities.Add(entity);
            await harness.Db.SaveChangesAsync();
            id = entity.Id;
        }

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var loaded = await harness.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            loaded.CurrentBalance.Amount = 75m;
            await harness.Db.SaveChangesAsync();

            loaded.Version.Should().Be(2);
        }
    }

    [Fact]
    public async Task Concurrent_owned_value_object_only_updates_throw_DbUpdateConcurrencyException()
    {
        var dbName = $"owned-vo-concurrency-{Guid.NewGuid()}";
        Guid id;

        using (var setup = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Treasury",
                CurrentBalance = new OwnedMoney(1000m, "GHS")
            };
            entity.WithTenantId(Tenant).AsActive();
            setup.Db.OwnedValueObjectEntities.Add(entity);
            await setup.Db.SaveChangesAsync();
            id = entity.Id;
        }

        using var writerA = new VersionEdgeHarness(dbName);
        using var writerB = new VersionEdgeHarness(dbName);

        var a = await writerA.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
        var b = await writerB.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);

        a.CurrentBalance = new OwnedMoney(900m, "GHS");
        await writerA.Db.SaveChangesAsync();
        a.Version.Should().Be(2);

        b.CurrentBalance = new OwnedMoney(800m, "GHS");
        var act = async () => await writerB.Db.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task Mutating_only_nested_owned_value_object_increments_Version()
    {
        var dbName = $"owned-vo-nested-{Guid.NewGuid()}";
        Guid id;

        using (var setup = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Imprest",
                CurrentBalance = new OwnedMoney(100m, "GHS"),
                Details = new OwnedDetails { Label = "Ops", Limit = new OwnedMoney(500m, "GHS") }
            };
            entity.WithTenantId(Tenant).AsActive();
            setup.Db.OwnedValueObjectEntities.Add(entity);
            await setup.Db.SaveChangesAsync();
            id = entity.Id;
        }

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var loaded = await harness.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            loaded.Details.Limit.Amount = 750m;
            await harness.Db.SaveChangesAsync();

            loaded.Version.Should().Be(2);
        }
    }

    [Fact]
    public async Task Clearing_optional_owned_value_object_increments_Version()
    {
        var dbName = $"owned-vo-clear-{Guid.NewGuid()}";
        Guid id;

        using (var setup = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Capped Account",
                CurrentBalance = new OwnedMoney(100m, "GHS"),
                OptionalLimit = new OwnedMoney(500m, "GHS")
            };
            entity.WithTenantId(Tenant).AsActive();
            setup.Db.OwnedValueObjectEntities.Add(entity);
            await setup.Db.SaveChangesAsync();
            id = entity.Id;
        }

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var loaded = await harness.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            loaded.OptionalLimit = null;
            await harness.Db.SaveChangesAsync();

            loaded.Version.Should().Be(2);
        }
    }

    [Fact]
    public async Task Removing_owned_collection_item_increments_Version()
    {
        var dbName = $"owned-vo-collection-{Guid.NewGuid()}";
        Guid id;

        using (var setup = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Allocated",
                CurrentBalance = new OwnedMoney(100m, "GHS"),
                Allocations = [new OwnedAllocation { Code = "A1", Amount = 100m }]
            };
            entity.WithTenantId(Tenant).AsActive();
            setup.Db.OwnedValueObjectEntities.Add(entity);
            await setup.Db.SaveChangesAsync();
            id = entity.Id;
        }

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var loaded = await harness.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            loaded.Allocations.Clear();
            await harness.Db.SaveChangesAsync();

            loaded.Version.Should().Be(2);
        }
    }

    [Fact]
    public async Task Unchanged_owned_value_object_save_does_not_increment_Version()
    {
        var dbName = $"owned-vo-noop-{Guid.NewGuid()}";
        Guid id;

        using (var setup = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Static",
                CurrentBalance = new OwnedMoney(100m, "GHS")
            };
            entity.WithTenantId(Tenant).AsActive();
            setup.Db.OwnedValueObjectEntities.Add(entity);
            await setup.Db.SaveChangesAsync();
            id = entity.Id;
        }

        using (var harness = new VersionEdgeHarness(dbName))
        {
            var loaded = await harness.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            await harness.Db.SaveChangesAsync();

            loaded.Version.Should().Be(1);
        }
    }

    [Fact]
    public async Task ConsumerAuditInterceptor_mutating_only_owned_value_object_increments_Version()
    {
        var dbName = $"owned-vo-consumer-{Guid.NewGuid()}";
        Guid id;

        using (var setup = new VersionEdgeHarness(dbName))
        {
            var entity = new OwnedValueObjectEntity
            {
                AccountName = "Consumer Account",
                CurrentBalance = new OwnedMoney(100m, "GHS")
            };
            entity.WithTenantId(Tenant).AsActive();
            setup.Db.OwnedValueObjectEntities.Add(entity);
            await setup.Db.SaveChangesAsync();
            id = entity.Id;
        }

        var consumerInterceptor = new ConsumerAuditInterceptor(NullLogger<ConsumerAuditInterceptor>.Instance);
        consumerInterceptor.SetContext(Tenant, "consumer-worker");

        using (var harness = new VersionEdgeHarness(dbName, consumerInterceptor))
        {
            var loaded = await harness.Db.OwnedValueObjectEntities.SingleAsync(e => e.Id == id);
            loaded.CurrentBalance = new OwnedMoney(400m, "GHS");
            await harness.Db.SaveChangesAsync();

            loaded.Version.Should().Be(2);
        }
    }
}
