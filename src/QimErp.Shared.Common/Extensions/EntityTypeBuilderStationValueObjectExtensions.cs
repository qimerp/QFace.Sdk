namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderStationValueObjectExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureStation<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, StationValueObject>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, station =>
        {
            station.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            station.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");

            station.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            if (includeIndex) station.HasIndex(p => p.Id);
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalStation<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, StationValueObject?>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, station =>
        {
            station.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();
            
            station.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");
            
            station.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            if (includeIndex) station.HasIndex(p => p.Id);
        });
        
        return builder;
    }
}
