namespace QFace.Sdk.MongoDb.MultiTenant.Repositories;

public interface ITenantUserRepository : IMongoRepository<TenantUser>
{
    Task<IEnumerable<TenantUser>> GetTenantsByUserIdAsync(
        string userId, 
        bool includeInactive = false, 
        CancellationToken cancellationToken = default);
        
    Task<IEnumerable<TenantUser>> GetUsersByTenantIdAsync(
        string tenantId, 
        bool includeInactive = false, 
        CancellationToken cancellationToken = default);
        
    Task<TenantUser?> GetTenantUserAsync(
        string userId, 
        string tenantId, 
        CancellationToken cancellationToken = default);
        
    Task<bool> HasTenantAccessAsync(
        string userId, 
        string tenantId, 
        CancellationToken cancellationToken = default);
}