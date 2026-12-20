namespace QFace.Sdk.MongoDb.Repositories;

public class MongoRepository<TDocument> : IMongoRepository<TDocument> where TDocument : BaseDocument
{
    protected readonly IMongoCollection<TDocument> _collection;
    protected readonly ILogger<MongoRepository<TDocument>> _logger;

    public string CollectionName { get; }

    public MongoRepository(
        IMongoDatabase database,
        string collectionName,
        ILogger<MongoRepository<TDocument>> logger)
    {
        _collection = database.GetCollection<TDocument>(collectionName);
        _logger = logger;
        CollectionName = collectionName;
    }

    public virtual async Task<IEnumerable<TDocument>> GetAllAsync(
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filters = new List<FilterDefinition<TDocument>>();
                
            if (!includeInactive)
            {
                filters.Add(Builders<TDocument>.Filter.Eq(doc => doc.IsActive, true));
            }
                
            var filter = filters.Count > 0
                ? Builders<TDocument>.Filter.And(filters)
                : Builders<TDocument>.Filter.Empty;

            return await _collection.Find(filter).ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving all documents from collection {CollectionName}", CollectionName);
            return Enumerable.Empty<TDocument>();
        }
    }

    public virtual async Task<TDocument> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filter = Builders<TDocument>.Filter.Eq(doc => doc.Id, id);
            return await _collection.Find(filter).FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving document {Id} from collection {CollectionName}", 
                id, CollectionName);
            return null;
        }
    }

    public virtual async Task<TDocument> FindOneAsync(
        Expression<Func<TDocument, bool>> filterExpression, 
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filters = new List<FilterDefinition<TDocument>>
            {
                Builders<TDocument>.Filter.Where(filterExpression)
            };
                
            if (!includeInactive)
            {
                filters.Add(Builders<TDocument>.Filter.Eq(doc => doc.IsActive, true));
            }
                
            var filter = Builders<TDocument>.Filter.And(filters);
            return await _collection.Find(filter).FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding document in collection {CollectionName}", CollectionName);
            return null;
        }
    }

    public virtual async Task<IEnumerable<TDocument>> FindAsync(
        Expression<Func<TDocument, bool>> filterExpression, 
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filters = new List<FilterDefinition<TDocument>>
            {
                Builders<TDocument>.Filter.Where(filterExpression)
            };
                
            if (!includeInactive)
            {
                filters.Add(Builders<TDocument>.Filter.Eq(doc => doc.IsActive, true));
            }
                
            var filter = Builders<TDocument>.Filter.And(filters);
            return await _collection.Find(filter).ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding documents in collection {CollectionName}", CollectionName);
            return Enumerable.Empty<TDocument>();
        }
    }

    public virtual async Task InsertOneAsync(
        TDocument document,
        CancellationToken cancellationToken = default)
    {
        try
        {
            document.CreatedDate = DateTime.UtcNow;
            document.LastModifiedDate = DateTime.UtcNow;
                
            await _collection.InsertOneAsync(document, null, cancellationToken);
            _logger.LogInformation("Document {Id} inserted into collection {CollectionName}", 
                document.Id, CollectionName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting document into collection {CollectionName}", 
                CollectionName);
            throw;
        }
    }

    public virtual async Task InsertManyAsync(
        IEnumerable<TDocument> documents,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var now = DateTime.UtcNow;
            foreach (var document in documents)
            {
                document.CreatedDate = now;
                document.LastModifiedDate = now;
            }
                
            await _collection.InsertManyAsync(documents, null, cancellationToken);
            _logger.LogInformation("Multiple documents inserted into collection {CollectionName}", 
                CollectionName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting multiple documents into collection {CollectionName}", 
                CollectionName);
            throw;
        }
    }

    public virtual async Task<bool> UpdateAsync(
        TDocument document,
        CancellationToken cancellationToken = default)
    {
        try
        {
            document.LastModifiedDate = DateTime.UtcNow;

            var filter = Builders<TDocument>.Filter.Eq(doc => doc.Id, document.Id);
            var result = await _collection.ReplaceOneAsync(filter, document, 
                new ReplaceOptions { IsUpsert = false }, cancellationToken);

            var success = result.IsAcknowledged && result.ModifiedCount > 0;
            if (success)
            {
                _logger.LogInformation("Document {Id} updated in collection {CollectionName}", 
                    document.Id, CollectionName);
            }
            else
            {
                _logger.LogWarning("Document {Id} not updated in collection {CollectionName}. Result: {Result}", 
                    document.Id, CollectionName, result.ToJson());
            }
                
            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating document {Id} in collection {CollectionName}", 
                document.Id, CollectionName);
            return false;
        }
    }

    public virtual async Task<bool> ReplaceOneAsync(
        TDocument document,
        CancellationToken cancellationToken = default)
    {
        try
        {
            document.LastModifiedDate = DateTime.UtcNow;

            var filter = Builders<TDocument>.Filter.Eq(doc => doc.Id, document.Id);
            var result = await _collection.ReplaceOneAsync(filter, document, 
                new ReplaceOptions { IsUpsert = true }, cancellationToken);

            var success = result.IsAcknowledged && (result.ModifiedCount > 0 || result.UpsertedId != null);
            if (success)
            {
                _logger.LogInformation("Document {Id} replaced in collection {CollectionName}", 
                    document.Id, CollectionName);
            }
            else
            {
                _logger.LogWarning("Document {Id} not replaced in collection {CollectionName}. Result: {Result}", 
                    document.Id, CollectionName, result.ToJson());
            }
                
            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error replacing document {Id} in collection {CollectionName}", 
                document.Id, CollectionName);
            return false;
        }
    }

    public virtual async Task<bool> DeleteByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filter = Builders<TDocument>.Filter.Eq(doc => doc.Id, id);
            var result = await _collection.DeleteOneAsync(filter, cancellationToken);

            var success = result.IsAcknowledged && result.DeletedCount > 0;
            if (success)
            {
                _logger.LogInformation("Document {Id} deleted from collection {CollectionName}", 
                    id, CollectionName);
            }
            else
            {
                _logger.LogWarning("Document {Id} not deleted from collection {CollectionName}", 
                    id, CollectionName);
            }
                
            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting document {Id} from collection {CollectionName}", 
                id, CollectionName);
            return false;
        }
    }

    public virtual async Task<bool> SoftDeleteByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filter = Builders<TDocument>.Filter.Eq(doc => doc.Id, id);
            var update = Builders<TDocument>.Update
                .Set(doc => doc.IsActive, false)
                .Set(doc => doc.LastModifiedDate, DateTime.UtcNow);

            var result = await _collection.UpdateOneAsync(filter, update, null, cancellationToken);

            var success = result.IsAcknowledged && result.ModifiedCount > 0;
            if (success)
            {
                _logger.LogInformation("Document {Id} soft-deleted in collection {CollectionName}", 
                    id, CollectionName);
            }
            else
            {
                _logger.LogWarning("Document {Id} not soft-deleted in collection {CollectionName}", 
                    id, CollectionName);
            }
                
            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error soft-deleting document {Id} in collection {CollectionName}", 
                id, CollectionName);
            return false;
        }
    }

    public virtual async Task<bool> RestoreByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filter = Builders<TDocument>.Filter.Eq(doc => doc.Id, id);
            var update = Builders<TDocument>.Update
                .Set(doc => doc.IsActive, true)
                .Set(doc => doc.LastModifiedDate, DateTime.UtcNow);

            var result = await _collection.UpdateOneAsync(filter, update, null, cancellationToken);

            var success = result.IsAcknowledged && result.ModifiedCount > 0;
            if (success)
            {
                _logger.LogInformation("Document {Id} restored in collection {CollectionName}", 
                    id, CollectionName);
            }
            else
            {
                _logger.LogWarning("Document {Id} not restored in collection {CollectionName}", 
                    id, CollectionName);
            }
                
            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error restoring document {Id} in collection {CollectionName}", 
                id, CollectionName);
            return false;
        }
    }

    public virtual Task CreateIndexesAsync(CancellationToken cancellationToken = default)
    {
        var indexes = new List<CreateIndexModel<TDocument>>();
            
        indexes.Add(new CreateIndexModel<TDocument>(
            Builders<TDocument>.IndexKeys.Text("$**"), 
            new CreateIndexOptions { Background = true, Name = "text_idx" }
        ));

        return _collection.Indexes.CreateManyAsync(indexes, cancellationToken);
    }
        
    public virtual async Task<long> CountAsync(
        Expression<Func<TDocument, bool>> filterExpression = null,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filters = new List<FilterDefinition<TDocument>>();
                
            if (filterExpression != null)
            {
                filters.Add(Builders<TDocument>.Filter.Where(filterExpression));
            }
                
            if (!includeInactive)
            {
                filters.Add(Builders<TDocument>.Filter.Eq(doc => doc.IsActive, true));
            }
                
            var filter = filters.Count > 0
                ? Builders<TDocument>.Filter.And(filters)
                : Builders<TDocument>.Filter.Empty;
                
            return await _collection.CountDocumentsAsync(filter, null, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error counting documents in collection {CollectionName}", CollectionName);
            return 0;
        }
    }
        
    public virtual async Task<BulkWriteResult<TDocument>> BulkWriteAsync(
        IEnumerable<WriteModel<TDocument>> writeModels,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _collection.BulkWriteAsync(writeModels, null, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing bulk write in collection {CollectionName}", CollectionName);
            throw;
        }
    }
        
    public virtual async Task<(IEnumerable<TDocument> Items, long TotalCount)> FindWithPagingAsync(
        Expression<Func<TDocument, bool>> filterExpression,
        Expression<Func<TDocument, object>> sortExpression,
        bool sortDescending = false,
        int page = 1,
        int pageSize = 20,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filters = new List<FilterDefinition<TDocument>>();
                
            if (filterExpression != null)
            {
                filters.Add(Builders<TDocument>.Filter.Where(filterExpression));
            }
                
            if (!includeInactive)
            {
                filters.Add(Builders<TDocument>.Filter.Eq(doc => doc.IsActive, true));
            }
                
            var filter = filters.Count > 0
                ? Builders<TDocument>.Filter.And(filters)
                : Builders<TDocument>.Filter.Empty;
                
            var sort = sortDescending
                ? Builders<TDocument>.Sort.Descending(sortExpression)
                : Builders<TDocument>.Sort.Ascending(sortExpression);
                
            var totalCount = await _collection.CountDocumentsAsync(filter, null, cancellationToken);
                
            var items = await _collection.Find(filter)
                .Sort(sort)
                .Skip((page - 1) * pageSize)
                .Limit(pageSize)
                .ToListAsync(cancellationToken);
                
            return (items, totalCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding documents with paging in collection {CollectionName}", CollectionName);
            return (Enumerable.Empty<TDocument>(), 0);
        }
    }
}