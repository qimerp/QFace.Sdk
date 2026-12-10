namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderCostCenterValueObjectExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureCostCenter<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, CostCenterValueObject>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, costCenter =>
        {
            costCenter.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            costCenter.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code")
                .IsRequired();

            costCenter.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            costCenter.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) costCenter.HasIndex(p => p.Id);
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalCostCenter<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, CostCenterValueObject?>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, costCenter =>
        {
            costCenter.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            costCenter.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code")
                .IsRequired();

            costCenter.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            costCenter.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) costCenter.HasIndex(p => p.Id);
        });

        return builder;
    }
}
