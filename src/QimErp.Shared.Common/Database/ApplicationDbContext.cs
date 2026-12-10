using QimErp.Shared.Common.Database.Conventions;
using QimErp.Shared.Common.Extensions;
using QimErp.Shared.Common.Services.MultiTenancy;
using QimErp.Shared.Common.Workflow.Configurations;

namespace QimErp.Shared.Common.Database;

public abstract class ApplicationDbContext<TContext>(
    DbContextOptions<TContext> options,
    ITenantContext tenantContext)
    : DbContext(options), IWorkflowAwareContext, IScopedQueryFilterContext
    where TContext : DbContext
{
    protected readonly ITenantContext _tenantContext = tenantContext;

    /// <summary>Never null (NoTenantSentinel fails the filter closed); must stay a DbContext instance member or EF bakes one tenant id into cached SQL.</summary>
    public string CurrentTenantId
    {
        get
        {
            var tenantId = _tenantContext.TenantId;
            return string.IsNullOrEmpty(tenantId) ? ModelBuilderExtensions.NoTenantSentinel : tenantId;
        }
    }

    /// <summary>Must stay a DbContext instance member, like <see cref="CurrentTenantId"/>.</summary>
    public bool CompanyFilterActive => CompanyContext.CurrentScope.FilterActive;

    public string[] AllowedCompanyIds => CompanyContext.CurrentScope.AllowedCompanyIds;

    public DbSet<AppSetting> AppSettings { get; set; }
    public DbSet<Import> Imports { get; set; }
    public DbSet<EntityWorkflowStep> EntityWorkflowSteps { get; set; }
    public DbSet<EntityCodeConfig> EntityCodeConfigs { get; set; }
    public DbSet<EntityCodeReservation> EntityCodeReservations { get; set; }
    public DbSet<TenantPluginFlag> TenantPluginFlags { get; set; }

    public DbSet<OutboxMessage> OutboxMessages { get; set; }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<Enum>().HaveConversion<string>();
        configurationBuilder.Conventions.Add(_ => new EnumToStringConvention());
        configurationBuilder.Conventions.Add(_ => new DecimalPrecisionConvention());
        configurationBuilder.Conventions.Add(_ => new TenantCompanyQueryFilterConvention(this));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new AppSettingConfiguration());
        modelBuilder.ApplyConfiguration(new ImportConfiguration());
        modelBuilder.ApplyConfiguration(new EntityWorkflowStepConfiguration());
        modelBuilder.ApplyConfiguration(new EntityCodeConfigConfiguration());
        modelBuilder.ApplyConfiguration(new EntityCodeReservationConfiguration());
        modelBuilder.ApplyConfiguration(new TenantPluginFlagConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
