namespace QimErp.Shared.Common.Database.Configurations;

public abstract class EmployeeBaseConfiguration<TEmployee> : AuditableEntityConfiguration<TEmployee>
    where TEmployee : EmployeeBase
{
    public override void Configure(EntityTypeBuilder<TEmployee> builder)
    {
        base.Configure(builder);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedNever();

        builder.Property(e => e.Code)
            .IsRequired();

        builder.Property(e => e.FirstName)
            .IsRequired();

        builder.Property(e => e.LastName)
            .IsRequired();

        builder.HasIndex(e => new { e.TenantId, e.CompanyId, e.Code })
            .IsUnique();

        builder.HasIndex(e => new { e.TenantId, e.Email })
            .IsUnique()
            .HasFilter("\"Email\" IS NOT NULL");

        builder.HasIndex(e => new { e.TenantId, e.CompanyId, e.IsVisibleAcrossCompanies });

        builder.HasIndex(e => e.CurrentSupervisorId);
        
        builder.HasIndex(e => e.CurrentOrganizationalUnitId);
        
        builder.HasIndex(e => e.CurrentJobTitleId);
        
        builder.HasIndex(e => e.CurrentStationId);
        
        builder.HasIndex(e => e.CurrentJobStatusId);

        builder.Ignore(e => e.IsActive);
        builder.Ignore(e => e.FullName);
        builder.Ignore(e => e.IsFemale);
    }
}

