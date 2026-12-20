namespace QimErp.Shared.Common.Database.Configurations;

public abstract class CostCenterBaseConfiguration<TCostCenter> : AuditableEntityConfiguration<TCostCenter>
    where TCostCenter : CostCenterBase
{
    public override void Configure(EntityTypeBuilder<TCostCenter> builder)
    {
        base.Configure(builder);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedNever();

        builder.Property(e => e.Code)
            .IsRequired();

        builder.Property(e => e.Name)
            .IsRequired();

        builder.HasIndex(e => new { e.Code, e.TenantId })
            .IsUnique()
            .HasDatabaseName("IX_CostCenters_TenantId_Code");

        builder.Ignore(e => e.IsActive);
    }
}
