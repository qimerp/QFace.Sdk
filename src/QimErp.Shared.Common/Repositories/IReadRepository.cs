namespace QimErp.Shared.Common.Repositories;

public interface IReadRepository<TEntity, TKey>
    where TEntity : class
{
    Task<TEntity?> GetByIdAsync(TKey id, bool isTracking = true, CancellationToken cancellationToken = default);
    
    IQueryable<TEntity> GetQueryable(bool isTracking = true);
    
    Task<List<TEntity>> GetAllAsync(bool isTracking = true, CancellationToken cancellationToken = default);
    
    Task<bool> ExistsAsync(TKey id, bool isTracking = true, CancellationToken cancellationToken = default);
}

