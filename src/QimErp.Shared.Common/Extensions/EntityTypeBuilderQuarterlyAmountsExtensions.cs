namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderQuarterlyAmountsExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureQuarterlyAmounts<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, QuarterlyAmounts?>> navigationExpression,
        string columnNamePrefix)
        where TEntity : class
    {
        var ownsOne = builder.OwnsOne(navigationExpression, quarterly =>
        {
            // Amount is required so EF can tell whether the owned entity exists.
            quarterly.OwnsOne(q => q.Q1, q1Money =>
            {
                q1Money.Property(m => m.Amount)
                    .IsRequired()
                    .HasColumnName($"{columnNamePrefix}Q1Amount");

                q1Money.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}Q1AmountCurrencyCode");

                q1Money.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}Q1AmountExchangeRate");

                q1Money.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}Q1AmountBaseCurrencyAmount");
            });

            quarterly.OwnsOne(q => q.Q2, q2Money =>
            {
                q2Money.Property(m => m.Amount)
                    .IsRequired()
                    .HasColumnName($"{columnNamePrefix}Q2Amount");

                q2Money.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}Q2AmountCurrencyCode");

                q2Money.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}Q2AmountExchangeRate");

                q2Money.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}Q2AmountBaseCurrencyAmount");
            });

            quarterly.OwnsOne(q => q.Q3, q3Money =>
            {
                q3Money.Property(m => m.Amount)
                    .IsRequired()
                    .HasColumnName($"{columnNamePrefix}Q3Amount");

                q3Money.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}Q3AmountCurrencyCode");

                q3Money.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}Q3AmountExchangeRate");

                q3Money.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}Q3AmountBaseCurrencyAmount");
            });

            quarterly.OwnsOne(q => q.Q4, q4Money =>
            {
                q4Money.Property(m => m.Amount)
                    .IsRequired()
                    .HasColumnName($"{columnNamePrefix}Q4Amount");

                q4Money.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}Q4AmountCurrencyCode");

                q4Money.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}Q4AmountExchangeRate");

                q4Money.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}Q4AmountBaseCurrencyAmount");
            });
        });
        
        return builder;
    }
}
