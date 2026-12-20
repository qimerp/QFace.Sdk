namespace QimErp.Shared.Common.Database.Configurations;

public abstract class OrganizationalUnitBaseConfiguration<TOrganizationalUnit> : AuditableEntityConfiguration<TOrganizationalUnit>
    where TOrganizationalUnit : OrganizationalUnitBase
{
    public override void Configure(EntityTypeBuilder<TOrganizationalUnit> builder)
    {
        base.Configure(builder);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedNever();

        builder.Property(e => e.Name)
            .IsRequired();

        builder.HasIndex(e => new { e.Code, e.TenantId })
            .IsUnique()
            .HasFilter("\"Code\" IS NOT NULL")
            .HasDatabaseName("IX_OrganizationalUnits_TenantId_Code");

        builder.Ignore(e => e.IsActive);
    }
}
