using QFace.Sdk.MongoDb.MultiTenant.Dtos;

namespace QFace.Sdk.MongoDb.MultiTenant.Services;

public interface ITenantService
{
    Task<Tenant?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
        
    Task<Tenant?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
        
    Task<IEnumerable<Tenant>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
        
    Task<string> CreateAsync(Tenant tenant, CancellationToken cancellationToken = default);

    Task<TenantCreationResult> CreateTenantAsync(
        TenantCreationRequest request,
        CancellationToken cancellationToken = default);
        
    Task<bool> UpdateAsync(Tenant tenant, CancellationToken cancellationToken = default);
        
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
        
    Task<bool> ProvisionAsync(string id, CancellationToken cancellationToken = default);
        
    Task<IEnumerable<Tenant>> GetAccessibleTenantsAsync(
        string userId, 
        bool includeInactive = false, 
        CancellationToken cancellationToken = default);
        
    Task<bool> ValidateTenantAccessAsync(
        string userId, 
        string tenantId, 
        CancellationToken cancellationToken = default);
}