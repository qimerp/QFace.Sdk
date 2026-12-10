namespace QFace.Sdk.MongoDb.MultiTenant.Repositories;

/// <summary>Decorator that scopes every operation to the current tenant from ITenantAccessor.</summary>
public class TenantAwareRepository<TDocument> : IMongoRepository<TDocument> 
    where TDocument : TenantBaseDocument
{
    private readonly IMongoRepository<TDocument> _innerRepository;
    private readonly ITenantAccessor _tenantAccessor;
    private readonly ILogger<TenantAwareRepository<TDocument>> _logger;
        
    public string CollectionName => _innerRepository.CollectionName;
        
    public TenantAwareRepository(
        IMongoRepository<TDocument> innerRepository,
        ITenantAccessor tenantAccessor,
        ILogger<TenantAwareRepository<TDocument>> logger)
    {
        _innerRepository = innerRepository ?? throw new ArgumentNullException(nameof(innerRepository));
        _tenantAccessor = tenantAccessor ?? throw new ArgumentNullException(nameof(tenantAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }
        
    public async Task<IEnumerable<TDocument>> GetAllAsync(
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for GetAllAsync operation");
            return new List<TDocument>();
        }
            
        return await _innerRepository.FindAsync(
            doc => doc.TenantId == tenantId,
            includeInactive,
            cancellationToken);
    }
        
    public async Task<TDocument> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for GetByIdAsync operation");
            return null;
        }
            
        return await _innerRepository.FindOneAsync(
            doc => doc.Id == id && doc.TenantId == tenantId,
            true, // includeInactive
            cancellationToken);
    }
        
    public async Task<TDocument> FindOneAsync(
        Expression<Func<TDocument, bool>> filterExpression,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for FindOneAsync operation");
            return null;
        }
            
        var tenantFilter = BuildTenantFilter(filterExpression, tenantId);
            
        return await _innerRepository.FindOneAsync(
            tenantFilter,
            includeInactive,
            cancellationToken);
    }
        
    public async Task<IEnumerable<TDocument>> FindAsync(
        Expression<Func<TDocument, bool>> filterExpression,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for FindAsync operation");
            return new List<TDocument>();
        }
            
        var tenantFilter = BuildTenantFilter(filterExpression, tenantId);
            
        return await _innerRepository.FindAsync(
            tenantFilter,
            includeInactive,
            cancellationToken);
    }
        
    public async Task InsertOneAsync(
        TDocument document,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for InsertOneAsync operation");
            throw new InvalidOperationException("Cannot insert document: No tenant context available");
        }
            
        document.TenantId = tenantId;
            
        await _innerRepository.InsertOneAsync(
            document,
            cancellationToken);
    }
        
    public async Task InsertManyAsync(
        IEnumerable<TDocument> documents,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for InsertManyAsync operation");
            throw new InvalidOperationException("Cannot insert documents: No tenant context available");
        }
            
        foreach (var document in documents)
        {
            document.TenantId = tenantId;
        }
            
        await _innerRepository.InsertManyAsync(
            documents,
            cancellationToken);
    }
        
    public async Task<bool> UpdateAsync(
        TDocument document,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for UpdateAsync operation");
            return false;
        }
            
        var existingDoc = await GetByIdAsync(document.Id, cancellationToken);
        if (existingDoc == null)
        {
            _logger.LogWarning("Document {Id} not found or belongs to a different tenant", document.Id);
            return false;
        }
            
        document.TenantId = tenantId;
            
        return await _innerRepository.UpdateAsync(
            document,
            cancellationToken);
    }
        
    public async Task<bool> ReplaceOneAsync(
        TDocument document,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for ReplaceOneAsync operation");
            return false;
        }
            
        var existingDoc = await GetByIdAsync(document.Id, cancellationToken);
        if (existingDoc == null && !string.IsNullOrEmpty(document.Id))
        {
            _logger.LogWarning("Document {Id} not found or belongs to a different tenant", document.Id);
            return false;
        }
            
        document.TenantId = tenantId;
            
        return await _innerRepository.ReplaceOneAsync(
            document,
            cancellationToken);
    }
        
    public async Task<bool> DeleteByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for DeleteByIdAsync operation");
            return false;
        }
            
        var existingDoc = await GetByIdAsync(id, cancellationToken);
        if (existingDoc == null)
        {
            _logger.LogWarning("Document {Id} not found or belongs to a different tenant", id);
            return false;
        }
            
        // The inner repository's DeleteByIdAsync does not filter by tenant.
        var filter = Builders<TDocument>.Filter.And(
            Builders<TDocument>.Filter.Eq(doc => doc.Id, id),
            Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                
        var collection = GetCollection();
        var result = await collection.DeleteOneAsync(filter, cancellationToken);
            
        var success = result.IsAcknowledged && result.DeletedCount > 0;
        if (success)
        {
            _logger.LogInformation("Document {Id} deleted for tenant {TenantId}", id, tenantId);
        }
            
        return success;
    }
        
    public async Task<bool> SoftDeleteByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for SoftDeleteByIdAsync operation");
            return false;
        }
            
        var existingDoc = await GetByIdAsync(id, cancellationToken);
        if (existingDoc == null)
        {
            _logger.LogWarning("Document {Id} not found or belongs to a different tenant", id);
            return false;
        }
            
        var filter = Builders<TDocument>.Filter.And(
            Builders<TDocument>.Filter.Eq(doc => doc.Id, id),
            Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                
        var update = Builders<TDocument>.Update
            .Set(doc => doc.IsActive, false)
            .Set(doc => doc.LastModifiedDate, DateTime.UtcNow);
                
        var collection = GetCollection();
        var result = await collection.UpdateOneAsync(filter, update, null, cancellationToken);
            
        var success = result.IsAcknowledged && result.ModifiedCount > 0;
        if (success)
        {
            _logger.LogInformation("Document {Id} soft-deleted for tenant {TenantId}", id, tenantId);
        }
            
        return success;
    }
        
    public async Task<bool> RestoreByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for RestoreByIdAsync operation");
            return false;
        }
            
        var existingDoc = await GetByIdAsync(id, cancellationToken);
        if (existingDoc == null)
        {
            _logger.LogWarning("Document {Id} not found or belongs to a different tenant", id);
            return false;
        }
            
        var filter = Builders<TDocument>.Filter.And(
            Builders<TDocument>.Filter.Eq(doc => doc.Id, id),
            Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                
        var update = Builders<TDocument>.Update
            .Set(doc => doc.IsActive, true)
            .Set(doc => doc.LastModifiedDate, DateTime.UtcNow);
                
        var collection = GetCollection();
        var result = await collection.UpdateOneAsync(filter, update, null, cancellationToken);
            
        var success = result.IsAcknowledged && result.ModifiedCount > 0;
        if (success)
        {
            _logger.LogInformation("Document {Id} restored for tenant {TenantId}", id, tenantId);
        }
            
        return success;
    }
        
    public async Task CreateIndexesAsync(CancellationToken cancellationToken = default)
    {
        await _innerRepository.CreateIndexesAsync(cancellationToken);
            
        var collection = GetCollection();
        var indexModel = new CreateIndexModel<TDocument>(
            Builders<TDocument>.IndexKeys.Ascending(x => x.TenantId),
            new CreateIndexOptions { Background = true, Name = "tenant_idx" }
        );
            
        await collection.Indexes.CreateOneAsync(indexModel, cancellationToken: cancellationToken);
    }
        
    public async Task<long> CountAsync(
        Expression<Func<TDocument, bool>> filterExpression = null,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for CountAsync operation");
            return 0;
        }
            
        var tenantFilter = filterExpression != null 
            ? BuildTenantFilter(filterExpression, tenantId)
            : doc => doc.TenantId == tenantId;
            
        return await _innerRepository.CountAsync(
            tenantFilter,
            includeInactive,
            cancellationToken);
    }
        
    public async Task<BulkWriteResult<TDocument>> BulkWriteAsync(
        IEnumerable<WriteModel<TDocument>> writeModels,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for BulkWriteAsync operation");
            throw new InvalidOperationException("Cannot execute bulk write: No tenant context available");
        }
            
        var tenantWriteModels = new List<WriteModel<TDocument>>();
            
        foreach (var writeModel in writeModels)
        {
            if (writeModel is InsertOneModel<TDocument> insertModel)
            {
                var document = insertModel.Document;
                document.TenantId = tenantId;
                    
                tenantWriteModels.Add(new InsertOneModel<TDocument>(document));
            }
            else if (writeModel is UpdateOneModel<TDocument> updateModel)
            {
                var tenantFilter = Builders<TDocument>.Filter.And(
                    updateModel.Filter,
                    Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                    
                tenantWriteModels.Add(new UpdateOneModel<TDocument>(tenantFilter, updateModel.Update)
                {
                    IsUpsert = updateModel.IsUpsert,
                    ArrayFilters = updateModel.ArrayFilters
                });
            }
            else if (writeModel is UpdateManyModel<TDocument> updateManyModel)
            {
                var tenantFilter = Builders<TDocument>.Filter.And(
                    updateManyModel.Filter,
                    Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                    
                tenantWriteModels.Add(new UpdateManyModel<TDocument>(tenantFilter, updateManyModel.Update)
                {
                    IsUpsert = updateManyModel.IsUpsert,
                    ArrayFilters = updateManyModel.ArrayFilters
                });
            }
            else if (writeModel is ReplaceOneModel<TDocument> replaceModel)
            {
                var tenantFilter = Builders<TDocument>.Filter.And(
                    replaceModel.Filter,
                    Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                    
                var replacement = replaceModel.Replacement;
                replacement.TenantId = tenantId;
                    
                tenantWriteModels.Add(new ReplaceOneModel<TDocument>(tenantFilter, replacement)
                {
                    IsUpsert = replaceModel.IsUpsert
                });
            }
            else if (writeModel is DeleteOneModel<TDocument> deleteModel)
            {
                var tenantFilter = Builders<TDocument>.Filter.And(
                    deleteModel.Filter,
                    Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                    
                tenantWriteModels.Add(new DeleteOneModel<TDocument>(tenantFilter));
            }
            else if (writeModel is DeleteManyModel<TDocument> deleteManyModel)
            {
                var tenantFilter = Builders<TDocument>.Filter.And(
                    deleteManyModel.Filter,
                    Builders<TDocument>.Filter.Eq(doc => doc.TenantId, tenantId));
                    
                tenantWriteModels.Add(new DeleteManyModel<TDocument>(tenantFilter));
            }
            else
            {
                tenantWriteModels.Add(writeModel);
                _logger.LogWarning("Unknown write model type: {WriteModelType}", writeModel.GetType().Name);
            }
        }
            
        var collection = GetCollection();
        return await collection.BulkWriteAsync(tenantWriteModels, null, cancellationToken);
    }
        
    public async Task<(IEnumerable<TDocument> Items, long TotalCount)> FindWithPagingAsync(
        Expression<Func<TDocument, bool>> filterExpression,
        Expression<Func<TDocument, object>> sortExpression,
        bool sortDescending = false,
        int page = 1,
        int pageSize = 20,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantAccessor.GetCurrentTenantId();
            
        if (string.IsNullOrEmpty(tenantId))
        {
            _logger.LogWarning("No tenant ID available for FindWithPagingAsync operation");
            return (new List<TDocument>(), 0);
        }
            
        var tenantFilter = BuildTenantFilter(filterExpression, tenantId);
            
        return await _innerRepository.FindWithPagingAsync(
            tenantFilter,
            sortExpression,
            sortDescending,
            page,
            pageSize,
            includeInactive,
            cancellationToken);
    }
        
    private Expression<Func<TDocument, bool>> BuildTenantFilter(
        Expression<Func<TDocument, bool>> filterExpression, 
        string tenantId)
    {
        var parameter = Expression.Parameter(typeof(TDocument), "doc");
            
        var originalBody = ParameterReplacer.Replace(filterExpression.Body, filterExpression.Parameters[0], parameter);
            
        var tenantProperty = Expression.Property(parameter, nameof(TenantBaseDocument.TenantId));
        var tenantValue = Expression.Constant(tenantId);
        var tenantEquality = Expression.Equal(tenantProperty, tenantValue);
            
        var combinedBody = Expression.AndAlso(originalBody, tenantEquality);
            
        return Expression.Lambda<Func<TDocument, bool>>(combinedBody, parameter);
    }
        
    private IMongoCollection<TDocument> GetCollection()
    {
        var fieldInfo = _innerRepository.GetType()
            .GetField("_collection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                
        if (fieldInfo == null)
        {
            throw new InvalidOperationException("Could not access collection field on inner repository");
        }
            
        var collection = fieldInfo.GetValue(_innerRepository) as IMongoCollection<TDocument>;
            
        if (collection == null)
        {
            throw new InvalidOperationException("Collection field is null or not of expected type");
        }
            
        return collection;
    }
}
    
internal class ParameterReplacer : ExpressionVisitor
{
    private readonly ParameterExpression _oldParameter;
    private readonly Expression _newParameter;
        
    private ParameterReplacer(ParameterExpression oldParameter, Expression newParameter)
    {
        _oldParameter = oldParameter;
        _newParameter = newParameter;
    }
        
    public static Expression Replace(Expression expression, ParameterExpression oldParameter, Expression newParameter)
    {
        return new ParameterReplacer(oldParameter, newParameter).Visit(expression);
    }
        
    protected override Expression VisitParameter(ParameterExpression node)
    {
        return node == _oldParameter ? _newParameter : node;
    }
}