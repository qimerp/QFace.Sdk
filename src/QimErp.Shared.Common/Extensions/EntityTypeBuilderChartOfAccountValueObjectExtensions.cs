namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderChartOfAccountValueObjectExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureChartOfAccount<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, ChartOfAccountValueObject>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, account =>
        {
            account.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            account.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code")
                .IsRequired();

            account.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            account.Property(p => p.AccountType)
                .HasColumnName($"{columnNamePrefix}Type")
                .IsRequired();

            account.Property(p => p.NormalBalance)
                .HasColumnName($"{columnNamePrefix}NormalBalance")
                .IsRequired();

            account.Property(p => p.IsPostingAccount)
                .HasColumnName($"{columnNamePrefix}IsPostingAccount")
                .IsRequired();

            account.Property(p => p.IsContraAccount)
                .HasColumnName($"{columnNamePrefix}IsContraAccount")
                .IsRequired();

            account.Property(p => p.AccountCategoryName)
                .HasColumnName($"{columnNamePrefix}CategoryName");

            if (includeIndex) account.HasIndex(p => p.Id);
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalChartOfAccount<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, ChartOfAccountValueObject?>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, account =>
        {
            account.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            account.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code")
                .IsRequired();

            account.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            account.Property(p => p.AccountType)
                .HasColumnName($"{columnNamePrefix}Type")
                .IsRequired();

            account.Property(p => p.NormalBalance)
                .HasColumnName($"{columnNamePrefix}NormalBalance")
                .IsRequired();

            account.Property(p => p.IsPostingAccount)
                .HasColumnName($"{columnNamePrefix}IsPostingAccount")
                .IsRequired();

            account.Property(p => p.IsContraAccount)
                .HasColumnName($"{columnNamePrefix}IsContraAccount")
                .IsRequired();

            account.Property(p => p.AccountCategoryName)
                .HasColumnName($"{columnNamePrefix}CategoryName");

            if (includeIndex) account.HasIndex(p => p.Id);
        });

        return builder;
    }
}
