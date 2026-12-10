namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderJobTitleValueObjectExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureJobTitle<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, JobTitleValueObject>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, jobTitle =>
        {
            jobTitle.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            jobTitle.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");

            jobTitle.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            jobTitle.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) jobTitle.HasIndex(p => p.Id);
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalJobTitle<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, JobTitleValueObject?>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, jobTitle =>
        {
            jobTitle.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();
            
            jobTitle.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");
            
            jobTitle.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();
            
            jobTitle.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) jobTitle.HasIndex(p => p.Id);
        });
        
        return builder;
    }
}
