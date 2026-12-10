namespace QFace.Sdk.MongoDb.MultiTenant.Services
{
    public interface ITenantDatabaseManager
    {
        Task ProvisionTenantDatabaseAsync(Tenant tenant, CancellationToken cancellationToken = default);
        
        Task DeprovisionTenantDatabaseAsync(Tenant tenant, CancellationToken cancellationToken = default);
    }
}