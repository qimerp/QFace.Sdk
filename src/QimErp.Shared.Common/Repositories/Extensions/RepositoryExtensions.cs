namespace QimErp.Shared.Common.Repositories.Extensions;

public static class RepositoryExtensions
{
    public static async Task<(List<TEntity> Items, int TotalCount)> GetPaginatedAsync<TEntity>(
        this IQueryable<TEntity> query,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public static async Task<(List<TEntity> Items, int TotalCount)> GetPaginatedAsync<TEntity, TKey>(
        this IQueryable<TEntity> query,
        Expression<Func<TEntity, TKey>> orderBy,
        int pageNumber,
        int pageSize,
        bool ascending = true,
        CancellationToken cancellationToken = default)
        where TEntity : class
    {
        var orderedQuery = ascending
            ? query.OrderBy(orderBy)
            : query.OrderByDescending(orderBy);

        return await orderedQuery.GetPaginatedAsync(pageNumber, pageSize, cancellationToken);
    }
}

