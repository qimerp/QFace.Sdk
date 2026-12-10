using QFace.Sdk.BlobStorage.Extensions;

namespace QimErp.Shared.Common.Extensions;

public static class TemplateServiceExtensions
{
    /// <summary>Requires AddBlobStorageServices and IDistributedCacheService (Redis) to be registered first.</summary>
    public static IServiceCollection AddTemplateServices(this IServiceCollection services, IConfiguration configuration)
    {
        if (!services.Any(d => d.ServiceType == typeof(BlobStorageServicesMarker)))
            throw new InvalidOperationException("AddBlobStorageServices must be called before AddTemplateServices.");

        services.AddScoped<ITemplateService, TemplateService>();
        return services;
    }
}
