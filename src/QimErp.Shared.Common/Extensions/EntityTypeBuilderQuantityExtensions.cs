namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderQuantityExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureQuantity<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, Quantity>> navigationExpression,
        string columnNamePrefix)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, quantity =>
        {
            quantity.Property(q => q.Amount)
                .IsRequired()
                .HasColumnName(columnNamePrefix);

            quantity.Property(q => q.UnitOfMeasure)
                .HasColumnName($"{columnNamePrefix}UnitOfMeasure");
        });
#pragma warning restore CS8620

        return builder;
    }
}
