namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderOrganizationalUnitValueObjectExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureOrganizationalUnit<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, OrganizationalUnitValueObject>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, orgUnit =>
        {
            orgUnit.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            orgUnit.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");

            orgUnit.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            orgUnit.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) orgUnit.HasIndex(p => p.Id);
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalOrganizationalUnit<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, OrganizationalUnitValueObject?>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, orgUnit =>
        {
            orgUnit.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            orgUnit.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");

            orgUnit.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            orgUnit.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) orgUnit.HasIndex(p => p.Id);
        });

        return builder;
    }
}
