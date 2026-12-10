namespace QFace.Sdk.MongoDb.MultiTenant.Repositories;


public interface ITenantRepository : IMongoRepository<Tenant>
{
    Task<Tenant?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
        
    Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default);
        
    Task<bool> ExistsByCodeAsync(string code, CancellationToken cancellationToken = default);
        
    Task<bool> UpdateProvisioningStatusAsync(string id, bool isProvisioned, CancellationToken cancellationToken = default);
}

public class TenantRepository : MongoRepository<Tenant>, ITenantRepository
{
    public TenantRepository(
        IMongoDatabase database,
        string collectionName,
        ILogger<TenantRepository> logger)
        : base(database, collectionName, logger)
    {
    }
        
    public async Task<Tenant?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(code))
            return null;
                
        return await FindOneAsync(t => t.Code == code, cancellationToken: cancellationToken);
    }
        
    public async Task<bool> ExistsAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(id))
            return false;
                
        var count = await CountAsync(t => t.Id == id, cancellationToken: cancellationToken);
        return count > 0;
    }
        
    public async Task<bool> ExistsByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(code))
            return false;
                
        var count = await CountAsync(t => t.Code == code, cancellationToken: cancellationToken);
        return count > 0;
    }
        
    public async Task<bool> UpdateProvisioningStatusAsync(string id, bool isProvisioned, CancellationToken cancellationToken = default)
    {
        var filter = Builders<Tenant>.Filter.Eq(t => t.Id, id);
        var update = Builders<Tenant>.Update
            .Set(t => t.IsProvisioned, isProvisioned)
            .Set(t => t.LastModifiedDate, DateTime.UtcNow);
                
        if (isProvisioned)
        {
            update = update.Set(t => t.ProvisionedDate, DateTime.UtcNow);
        }
            
        var result = await _collection.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        return result.ModifiedCount > 0;
    }
        
    public override async Task CreateIndexesAsync(CancellationToken cancellationToken = default)
    {
        await base.CreateIndexesAsync(cancellationToken);
            
        var indexModel = new CreateIndexModel<Tenant>(
            Builders<Tenant>.IndexKeys.Ascending(t => t.Code),
            new CreateIndexOptions { Unique = true, Background = true, Name = "code_unique_idx" }
        );
            
        await _collection.Indexes.CreateOneAsync(indexModel, cancellationToken: cancellationToken);
            
        var typeIndexModel = new CreateIndexModel<Tenant>(
            Builders<Tenant>.IndexKeys.Ascending(t => t.TenantType),
            new CreateIndexOptions { Background = true, Name = "tenant_type_idx" }
        );
            
        await _collection.Indexes.CreateOneAsync(typeIndexModel, cancellationToken: cancellationToken);
    }
}