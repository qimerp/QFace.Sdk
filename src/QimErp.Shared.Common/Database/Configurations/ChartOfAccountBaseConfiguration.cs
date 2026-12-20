namespace QimErp.Shared.Common.Database.Configurations;

public abstract class ChartOfAccountBaseConfiguration<TChartOfAccount> : AuditableEntityConfiguration<TChartOfAccount>
    where TChartOfAccount : ChartOfAccountBase
{
    public override void Configure(EntityTypeBuilder<TChartOfAccount> builder)
    {
        base.Configure(builder);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedNever();

        builder.Property(e => e.Code)
            .IsRequired();

        builder.Property(e => e.Name)
            .IsRequired();

        builder.Property(e => e.AccountType)
            .IsRequired();

        builder.Property(e => e.NormalBalance)
            .IsRequired();

        builder.Property(e => e.IsPostingAccount)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(e => e.GlAccountId)
            .IsRequired();

        builder.HasIndex(e => new { e.Code, e.TenantId })
            .IsUnique()
            .HasDatabaseName("IX_ChartOfAccounts_TenantId_Code");

        builder.HasIndex(e => new { e.GlAccountId, e.TenantId })
            .HasDatabaseName("IX_ChartOfAccounts_GlAccountId_TenantId");

        builder.HasIndex(e => new { e.AccountType, e.TenantId })
            .HasDatabaseName("IX_ChartOfAccounts_AccountType_TenantId");

        builder.Ignore(e => e.IsActive);
    }
}
