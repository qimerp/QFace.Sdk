namespace QFace.Sdk.MongoDb.MultiTenant;

public class TenantRepositoryRegistrar
{
    public static void RegisterRepositoryFor<TDocument>(
        IServiceCollection services, 
        string? collectionName = null) 
        where TDocument : TenantBaseDocument
    {
        services.AddMongoRepository<TDocument>(collectionName);
            
        services.AddScoped<IMongoRepository<TDocument>>(sp =>
        {
            var baseRepository = sp.GetRequiredService<MongoRepository<TDocument>>();
                
            var tenantAccessor = sp.GetRequiredService<ITenantAccessor>();
                
            var logger = sp.GetRequiredService<ILogger<TenantAwareRepository<TDocument>>>();
                
            return new TenantAwareRepository<TDocument>(baseRepository, tenantAccessor, logger);
        });
    }
}