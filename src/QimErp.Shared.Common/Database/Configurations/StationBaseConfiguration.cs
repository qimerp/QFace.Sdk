namespace QimErp.Shared.Common.Database.Configurations;

public abstract class StationBaseConfiguration<TStation> : AuditableEntityConfiguration<TStation>
    where TStation : StationBase
{
    public override void Configure(EntityTypeBuilder<TStation> builder)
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
            .HasDatabaseName("IX_Stations_TenantId_Code");

        builder.HasIndex(e => e.OrganizationalUnitId)
            .HasFilter("\"OrganizationalUnitId\" IS NOT NULL")
            .HasDatabaseName("IX_Stations_OrganizationalUnitId");

        builder.Ignore(e => e.IsActive);
    }
}
