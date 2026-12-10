namespace QimErp.Shared.Common.Repositories;

public interface IRepository<TEntity, TKey> : IReadRepository<TEntity, TKey>, IWriteRepository<TEntity>
    where TEntity : class
{
}

