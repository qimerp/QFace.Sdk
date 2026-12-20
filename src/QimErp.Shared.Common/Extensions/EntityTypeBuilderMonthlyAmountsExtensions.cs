namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderMonthlyAmountsExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureMonthlyAmounts<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, MonthlyAmounts?>> navigationExpression,
        string columnNamePrefix)
        where TEntity : class
    {
        var ownsOne = builder.OwnsOne(navigationExpression, monthly =>
        {
            // Amount is required so EF can tell whether the owned entity exists.
            monthly.OwnsOne(m => m.January, janMoney =>
            {
                janMoney.Property(m => m.Amount)
                    .IsRequired()
                    .HasColumnName($"{columnNamePrefix}January");

                janMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}JanuaryCurrencyCode");

                janMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}JanuaryExchangeRate");

                janMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}JanuaryBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.February, febMoney =>
            {
                febMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}February");

                febMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}FebruaryCurrencyCode");

                febMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}FebruaryExchangeRate");

                febMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}FebruaryBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.March, marMoney =>
            {
                marMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}March");

                marMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}MarchCurrencyCode");

                marMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}MarchExchangeRate");

                marMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}MarchBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.April, aprMoney =>
            {
                aprMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}April");

                aprMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}AprilCurrencyCode");

                aprMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}AprilExchangeRate");

                aprMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}AprilBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.May, mayMoney =>
            {
                mayMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}May");

                mayMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}MayCurrencyCode");

                mayMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}MayExchangeRate");

                mayMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}MayBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.June, junMoney =>
            {
                junMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}June");

                junMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}JuneCurrencyCode");

                junMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}JuneExchangeRate");

                junMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}JuneBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.July, julMoney =>
            {
                julMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}July");

                julMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}JulyCurrencyCode");

                julMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}JulyExchangeRate");

                julMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}JulyBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.August, augMoney =>
            {
                augMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}August");

                augMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}AugustCurrencyCode");

                augMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}AugustExchangeRate");

                augMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}AugustBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.September, sepMoney =>
            {
                sepMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}September");

                sepMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}SeptemberCurrencyCode");

                sepMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}SeptemberExchangeRate");

                sepMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}SeptemberBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.October, octMoney =>
            {
                octMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}October");

                octMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}OctoberCurrencyCode");

                octMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}OctoberExchangeRate");

                octMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}OctoberBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.November, novMoney =>
            {
                novMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}November");

                novMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}NovemberCurrencyCode");

                novMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}NovemberExchangeRate");

                novMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}NovemberBaseCurrencyAmount");
            });

            monthly.OwnsOne(m => m.December, decMoney =>
            {
                decMoney.Property(m => m.Amount)
                    .HasColumnName($"{columnNamePrefix}December");

                decMoney.Property(m => m.CurrencyCode)
                    .HasColumnName($"{columnNamePrefix}DecemberCurrencyCode");

                decMoney.Property(m => m.ExchangeRate)
                    .HasDefaultValue(1.0m)
                    .HasColumnName($"{columnNamePrefix}DecemberExchangeRate");

                decMoney.Property(m => m.BaseCurrencyAmount)
                    .HasColumnName($"{columnNamePrefix}DecemberBaseCurrencyAmount");
            });
        });
        
        return builder;
    }
}
