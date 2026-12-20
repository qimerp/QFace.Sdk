namespace QFace.Sdk.Elasticsearch.Repositories
{
    public interface IElasticsearchRepository<TDocument> where TDocument : EsBaseDocument
    {
        string IndexName { get; }
        
        Task<IEnumerable<TDocument>> GetAllAsync(
            bool includeInactive = false,
            CancellationToken cancellationToken = default);

        Task<TDocument> GetByIdAsync(
            string id,
            CancellationToken cancellationToken = default);

        /// <summary>Page is 1-based; null fields searches all text fields.</summary>
        Task<(IEnumerable<TDocument> Documents, long Total)> SearchAsync(
            string searchText,
            string[] fields = null,
            int page = 1,
            int pageSize = 20,
            bool includeInactive = false,
            CancellationToken cancellationToken = default);

        /// <summary>Page is 1-based.</summary>
        Task<(IEnumerable<TDocument> Documents, long Total)> QueryAsync(
            Func<QueryContainerDescriptor<TDocument>, QueryContainer> queryDescriptor,
            int page = 1,
            int pageSize = 20,
            bool includeInactive = false,
            CancellationToken cancellationToken = default);

        /// <summary>Page is 1-based.</summary>
        Task<(IEnumerable<TDocument> Documents, long Total)> FilterAsync(
            Expression<Func<TDocument, bool>> filterExpression,
            int page = 1,
            int pageSize = 20,
            bool includeInactive = false,
            CancellationToken cancellationToken = default);

        Task<bool> IndexAsync(
            TDocument document,
            Refresh refresh= Refresh.WaitFor,
            CancellationToken cancellationToken = default);

        Task<bool> IndexManyAsync(
            IEnumerable<TDocument> documents,
            Refresh refresh= Refresh.WaitFor,
            CancellationToken cancellationToken = default);

        Task<bool> UpdateAsync(
            TDocument document,
            Refresh refresh= Refresh.WaitFor,
            CancellationToken cancellationToken = default);

        Task<bool> UpdatePartialAsync(
            string id,
            Func<ScriptDescriptor, IScript> scriptBuilder,
            Refresh refresh= Refresh.WaitFor,
            CancellationToken cancellationToken = default);

        Task<bool> DeleteAsync(
            string id,
            Refresh refresh= Refresh.WaitFor,
            CancellationToken cancellationToken = default);

        /// <summary>Sets IsActive to false.</summary>
        Task<bool> SoftDeleteAsync(
            string id,
             Refresh refresh= Refresh.WaitFor,
            CancellationToken cancellationToken = default);

        Task<bool> RestoreAsync(
            string id,
             Refresh refresh= Refresh.WaitFor,
            CancellationToken cancellationToken = default);

        Task<bool> IndexExistsAsync(CancellationToken cancellationToken = default);

        Task<bool> CreateIndexAsync(
            Func<CreateIndexDescriptor, ICreateIndexRequest> mappingSelector = null,
            CancellationToken cancellationToken = default);

        Task<bool> DeleteIndexAsync(CancellationToken cancellationToken = default);

        Task<long> CountAsync(
            Expression<Func<TDocument, bool>> filterExpression = null,
            bool includeInactive = false,
            CancellationToken cancellationToken = default);

        Task<TAggregate> AggregateAsync<TAggregate>(
            Func<AggregationContainerDescriptor<TDocument>, IAggregationContainer> aggregationSelector,
            Expression<Func<TDocument, bool>> filterExpression = null,
            bool includeInactive = false,
            CancellationToken cancellationToken = default) where TAggregate : class;
    }
}