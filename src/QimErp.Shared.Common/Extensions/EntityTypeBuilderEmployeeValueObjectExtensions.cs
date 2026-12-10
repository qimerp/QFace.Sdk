namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderEmployeeValueObjectExtensions
{
    private static void MapColumns<TEntity>(
        OwnedNavigationBuilder<TEntity, EmployeeValueObject> employee,
        string columnNamePrefix)
        where TEntity : class
    {
        employee.Property(p => p.Id)
            .HasColumnName($"{columnNamePrefix}Id")
            .IsRequired();

        employee.Property(p => p.Name)
            .HasColumnName($"{columnNamePrefix}Name")
            .IsRequired();

        employee.Property(p => p.Code)
            .HasColumnName($"{columnNamePrefix}Code")
            .IsRequired();

        employee.Property(p => p.Email)
            .HasColumnName($"{columnNamePrefix}Email");

        employee.Property(p => p.Picture)
            .HasColumnName($"{columnNamePrefix}ProfilePicture");

        employee.Property(p => p.JobTitle).HasColumnName($"{columnNamePrefix}JobTitle");
        employee.Property(p => p.JobTitleCode).HasColumnName($"{columnNamePrefix}JobTitleCode");
        employee.Property(p => p.OrganizationalUnit).HasColumnName($"{columnNamePrefix}OrganizationalUnit");
        employee.Property(p => p.OrganizationalUnitCode).HasColumnName($"{columnNamePrefix}OrganizationalUnitCode");
        employee.Property(p => p.Station).HasColumnName($"{columnNamePrefix}Station");
        employee.Property(p => p.StationCode).HasColumnName($"{columnNamePrefix}StationCode");
        employee.Property(p => p.Rank).HasColumnName($"{columnNamePrefix}Rank");
        employee.Property(p => p.RankCode).HasColumnName($"{columnNamePrefix}RankCode");
    }

    public static EntityTypeBuilder<TEntity> ConfigureEmployee<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, EmployeeValueObject>> navigationExpression,
        string columnNamePrefix = "Employee",
        bool includeIndex = false)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, employee =>
        {
            MapColumns(employee, columnNamePrefix);
            if (includeIndex) employee.HasIndex(p => p.Id);
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalEmployee<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, EmployeeValueObject?>> navigationExpression,
        string columnNamePrefix = "Employee",
        bool includeIndex = false)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, employee =>
        {
            MapColumns(employee, columnNamePrefix);
            if (includeIndex) employee.HasIndex(p => p.Id);
        });

        return builder;
    }
}
