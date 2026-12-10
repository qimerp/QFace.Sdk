namespace QimErp.Shared.Common.Extensions;

public static class EntityTypeBuilderJobStatusValueObjectExtensions
{
    public static EntityTypeBuilder<TEntity> ConfigureJobStatus<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, JobStatusValueObject>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
#pragma warning disable CS8620
        builder.OwnsOne(navigationExpression, jobStatus =>
        {
            jobStatus.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();

            jobStatus.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");

            jobStatus.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();

            jobStatus.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) jobStatus.HasIndex(p => p.Id);
        });
#pragma warning restore CS8620

        return builder;
    }

    public static EntityTypeBuilder<TEntity> ConfigureOptionalJobStatus<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, JobStatusValueObject?>> navigationExpression,
        string columnNamePrefix,
        bool includeIndex = false)
        where TEntity : class
    {
        builder.OwnsOne(navigationExpression, jobStatus =>
        {
            jobStatus.Property(p => p.Id)
                .HasColumnName($"{columnNamePrefix}Id")
                .IsRequired();
            
            jobStatus.Property(p => p.Code)
                .HasColumnName($"{columnNamePrefix}Code");
            
            jobStatus.Property(p => p.Name)
                .HasColumnName($"{columnNamePrefix}Name")
                .IsRequired();
            
            jobStatus.Property(p => p.Description)
                .HasColumnName($"{columnNamePrefix}Description");

            if (includeIndex) jobStatus.HasIndex(p => p.Id);
        });
        
        return builder;
    }
}
