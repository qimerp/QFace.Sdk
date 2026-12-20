namespace QFace.Sdk.MongoDb.Repositories;

public interface IMongoRepository<TDocument> where TDocument : BaseDocument
{
    string CollectionName { get; }
    
    Task<IEnumerable<TDocument>> GetAllAsync(
        bool includeInactive = false,
        CancellationToken cancellationToken = default);
    
    Task<TDocument> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default);
    
    Task<TDocument> FindOneAsync(
        Expression<Func<TDocument, bool>> filterExpression, 
        bool includeInactive = false,
        CancellationToken cancellationToken = default);
    
    Task<IEnumerable<TDocument>> FindAsync(
        Expression<Func<TDocument, bool>> filterExpression, 
        bool includeInactive = false,
        CancellationToken cancellationToken = default);

    Task InsertOneAsync(
        TDocument document,
        CancellationToken cancellationToken = default);
    
    Task InsertManyAsync(
        IEnumerable<TDocument> documents,
        CancellationToken cancellationToken = default);
    
    Task<bool> UpdateAsync(
        TDocument document,
        CancellationToken cancellationToken = default);
    
    Task<bool> ReplaceOneAsync(
        TDocument document,
        CancellationToken cancellationToken = default);
    
    Task<bool> DeleteByIdAsync(
        string id,
        CancellationToken cancellationToken = default);
    
    /// <summary>Sets IsActive to false.</summary>
    Task<bool> SoftDeleteByIdAsync(
        string id,
        CancellationToken cancellationToken = default);
    
    Task<bool> RestoreByIdAsync(
        string id,
        CancellationToken cancellationToken = default);
    
    Task CreateIndexesAsync(CancellationToken cancellationToken = default);
    
    Task<long> CountAsync(
        Expression<Func<TDocument, bool>> filterExpression = null,
        bool includeInactive = false,
        CancellationToken cancellationToken = default);
    
    Task<BulkWriteResult<TDocument>> BulkWriteAsync(
        IEnumerable<WriteModel<TDocument>> writeModels,
        CancellationToken cancellationToken = default);
    
    /// <summary>Page is 1-based.</summary>
    Task<(IEnumerable<TDocument> Items, long TotalCount)> FindWithPagingAsync(
        Expression<Func<TDocument, bool>> filterExpression,
        Expression<Func<TDocument, object>> sortExpression,
        bool sortDescending = false,
        int page = 1,
        int pageSize = 20,
        bool includeInactive = false,
        CancellationToken cancellationToken = default);
}