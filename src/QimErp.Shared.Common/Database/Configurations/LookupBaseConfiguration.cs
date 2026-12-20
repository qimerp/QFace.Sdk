namespace QimErp.Shared.Common.Database.Configurations;

public abstract class LookupBaseConfiguration<TLookup> : AuditableEntityConfiguration<TLookup>
    where TLookup : LookupBase
{
    public override void Configure(EntityTypeBuilder<TLookup> builder)
    {
        base.Configure(builder);

        builder.Property(l => l.Code)
            .IsRequired();

        builder.Property(l => l.Name)
            .IsRequired();

        builder.Property(l => l.DisplayOrder)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(l => l.IsSystemDefault)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(l => l.LookupType)
            .IsRequired();

        builder.HasIndex(l => new { l.TenantId, l.LookupType, l.Code })
            .IsUnique();

        builder.HasIndex(l => new { l.TenantId, l.LookupType, l.DataStatus });
        builder.HasIndex(l => new { l.TenantId, l.LookupType, l.DisplayOrder });
        builder.HasIndex(l => l.LookupType);
    }
}

