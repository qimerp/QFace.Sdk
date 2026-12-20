namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderMoneyExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureMoney<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, Money>> navigationExpression,
        string columnNamePrefix)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, money =>
        {
            money.Property(m => m.Amount)
                .IsRequired()
                .HasColumnName(columnNamePrefix);

            money.Property(m => m.CurrencyCode)
                .IsRequired()
                .HasColumnName($"{columnNamePrefix}CurrencyCode");

            money.Property(m => m.ExchangeRate)
                .IsRequired()
                .HasDefaultValue(1.0m)
                .HasColumnName($"{columnNamePrefix}ExchangeRate");

            money.Property(m => m.BaseCurrencyAmount)
                .HasColumnName($"{columnNamePrefix}BaseCurrencyAmount");

            money.Property(m => m.BuyRate)
                .HasColumnName($"{columnNamePrefix}BuyRate");

            money.Property(m => m.SellRate)
                .HasColumnName($"{columnNamePrefix}SellRate");
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalMoney<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, Money?>> navigationExpression,
        string columnNamePrefix)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, money =>
        {
            money.Property(m => m.Amount)
                .IsRequired()
                .HasColumnName(columnNamePrefix);

            money.Property(m => m.CurrencyCode)
                .IsRequired()
                .HasColumnName($"{columnNamePrefix}CurrencyCode");

            money.Property(m => m.ExchangeRate)
                .IsRequired()
                .HasDefaultValue(1.0m)
                .HasColumnName($"{columnNamePrefix}ExchangeRate");

            money.Property(m => m.BaseCurrencyAmount)
                .HasColumnName($"{columnNamePrefix}BaseCurrencyAmount");

            money.Property(m => m.BuyRate)
                .HasColumnName($"{columnNamePrefix}BuyRate");

            money.Property(m => m.SellRate)
                .HasColumnName($"{columnNamePrefix}SellRate");
        });

        return builder;
    }
}
