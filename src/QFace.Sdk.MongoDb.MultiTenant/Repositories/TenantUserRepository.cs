namespace QFace.Sdk.MongoDb.MultiTenant.Repositories
{
    public class TenantUserRepository : MongoRepository<TenantUser>, ITenantUserRepository
    {
        public TenantUserRepository(
            IMongoDatabase database,
            string collectionName,
            ILogger<TenantUserRepository> logger)
            : base(database, collectionName, logger)
        {
        }
        
        public async Task<IEnumerable<TenantUser>> GetTenantsByUserIdAsync(
            string userId, 
            bool includeInactive = false, 
            CancellationToken cancellationToken = default)
        {
            return await FindAsync(
                tu => tu.UserId == userId, 
                includeInactive, 
                cancellationToken: cancellationToken);
        }
        
        public async Task<IEnumerable<TenantUser>> GetUsersByTenantIdAsync(
            string tenantId, 
            bool includeInactive = false, 
            CancellationToken cancellationToken = default)
        {
            return await FindAsync(
                tu => tu.TenantId == tenantId, 
                includeInactive, 
                cancellationToken: cancellationToken);
        }
        
        public async Task<TenantUser?> GetTenantUserAsync(
            string userId, 
            string tenantId, 
            CancellationToken cancellationToken = default)
        {
            return await FindOneAsync(
                tu => tu.UserId == userId && tu.TenantId == tenantId,
                cancellationToken: cancellationToken);
        }
        
        public async Task<bool> HasTenantAccessAsync(
            string userId, 
            string tenantId, 
            CancellationToken cancellationToken = default)
        {
            var count = await CountAsync(
                tu => tu.UserId == userId && tu.TenantId == tenantId && tu.IsActive,
                cancellationToken: cancellationToken);
                
            return count > 0;
        }
        
        public override async Task CreateIndexesAsync(CancellationToken cancellationToken = default)
        {
            await base.CreateIndexesAsync(cancellationToken);
            
            var indexModel = new CreateIndexModel<TenantUser>(
                Builders<TenantUser>.IndexKeys
                    .Ascending(tu => tu.UserId)
                    .Ascending(tu => tu.TenantId),
                new CreateIndexOptions { Unique = true, Background = true, Name = "user_tenant_unique_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(indexModel, cancellationToken: cancellationToken);
            
            var userIdIndexModel = new CreateIndexModel<TenantUser>(
                Builders<TenantUser>.IndexKeys.Ascending(tu => tu.UserId),
                new CreateIndexOptions { Background = true, Name = "user_id_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(userIdIndexModel, cancellationToken: cancellationToken);
            
            var tenantIdIndexModel = new CreateIndexModel<TenantUser>(
                Builders<TenantUser>.IndexKeys.Ascending(tu => tu.TenantId),
                new CreateIndexOptions { Background = true, Name = "tenant_id_idx" }
            );
            
            await _collection.Indexes.CreateOneAsync(tenantIdIndexModel, cancellationToken: cancellationToken);
        }
    }
}