using QFace.Sdk.Extensions.Services;

namespace QFace.Sdk.MongoDb.MultiTenant;

public static class MultiTenantExtensions
{
    private static readonly HashSet<Type> ExcludedDocumentTypes = new();
    
    private static readonly HashSet<Type> ExcludedCollectionTypes = new();

    public static IServiceCollection AddMultiTenancyCore(this IServiceCollection services)
    {
        services.AddSingleton<ITenantAccessor, TenantAccessor>();
        services.AddSingleton<ICollectionNamingService, CollectionNamingService>();
        
        services.AddScoped<ITenantDatabaseManager, TenantDatabaseManager>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<ITenantService, TenantService>();
        
        return services;
    }

    public static IServiceCollection AddTenantManagementDb(
        this IServiceCollection services,
        IConfiguration configuration,
        string tenantManagementSectionName = "MongoDbManagement")
    {
        services.AddMongoRepositoryWithConnection<Tenant, TenantRepository>(
            configuration,
            tenantManagementSectionName,
            "tenants");
            
        services.AddMongoRepositoryWithConnection<TenantUser, TenantUserRepository>(
            configuration,
            tenantManagementSectionName,
            "tenant_users");
            
        services.AddMongoRepositoryWithConnection<User, UserRepository>(
            configuration,
            tenantManagementSectionName,
            "users");
            
        services.AddMongoRepositoryWithConnection<RefreshToken, RefreshTokenRepository>(
            configuration,
            tenantManagementSectionName,
            "refresh_tokens");
        
        services.AddScoped<ITenantRepository>(sp => sp.GetRequiredService<TenantRepository>());
        services.AddScoped<ITenantUserRepository>(sp => sp.GetRequiredService<TenantUserRepository>());
        services.AddScoped<IUserRepository>(sp => sp.GetRequiredService<UserRepository>());
        services.AddScoped<IRefreshTokenRepository>(sp => sp.GetRequiredService<RefreshTokenRepository>());

        return services;
    }

    public static IServiceCollection AddTenantDataDb(
        this IServiceCollection services,
        IConfiguration configuration,
        string tenantDataSectionName = "MongoDbData",
        Assembly[]? assembliesToScan = null)
    {
        services.AddMongoDb(
            configuration, 
            tenantDataSectionName,
            assembliesToScan: assembliesToScan
        );

        if (assembliesToScan is { Length: > 0 })
        {
            RegisterAllTenantAwareDocuments(services, assembliesToScan);
        }
            
        return services;
    }

    public static IServiceCollection AddMongoDbMultiTenancy(
        this IServiceCollection services,
        IConfiguration configuration,
        string tenantManagementSectionName = "MongoDbManagement",
        string tenantDataSectionName = "DefaultTenantDbData",
        Assembly[]? assembliesToScan = null,
        bool useAttributeFiltering = false)
    {
        services.AddMultiTenancyCore();

        services.AddTenantManagementDb(configuration, tenantManagementSectionName);

        services.AddTenantDataDb(
            configuration, 
            tenantDataSectionName, 
            assembliesToScan
        );
        
        return services;
    }

    public static IServiceCollection AddTenantAwareRepositoriesFromAttributes(
        this IServiceCollection services,
        Assembly[]? assemblies = null)
    {
        if (assemblies == null || assemblies.Length == 0)
        {
            assemblies = AppDomain.CurrentDomain.GetAssemblies();
        }
        
        RegisterAllTenantAwareDocuments(services, assemblies, true);
        
        return services;
    }
    
    private static void RegisterAllTenantAwareDocuments(
        IServiceCollection services, 
        Assembly[] assemblies,
        bool useAttributeFiltering = true)
    {
        var logger = services.BuildServiceProvider().GetService<ILogger<object>>();
        
        var query = assemblies
            .SelectMany(a => 
            {
                try { return a.GetTypes(); }
                catch { return Array.Empty<Type>(); }
            })
            .Where(t => t.IsClass && 
                       !t.IsAbstract && 
                       t.IsSubclassOf(typeof(TenantBaseDocument)) &&
                       !ExcludedDocumentTypes.Contains(t));
        
        if (useAttributeFiltering)
        {
            query = query.Where(t => t.GetCustomAttribute<TenantCollectionAttribute>() != null);
        }

        var documentTypes = query.ToList();
        logger?.LogInformation("Found {Count} document types for tenant-aware registration", documentTypes.Count);
        
        foreach (var docType in documentTypes)
        {
            try
            {
                string? collectionName = null;
                if (useAttributeFiltering)
                {
                    var collectionAttr = docType.GetCustomAttribute<TenantCollectionAttribute>();
                    collectionName = collectionAttr?.CollectionName;
                }
                
                RegisterRepositoryForType(services, docType, collectionName);
                
                logger?.LogInformation("Registered tenant-aware repository for {DocumentType}", docType.Name);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Failed to register tenant-aware repository for {DocumentType}", docType.Name);
            }
        }
    }
    
    private static void RegisterRepositoryForType(IServiceCollection services, Type documentType, string? collectionName)
    {
        var openMethod = typeof(TenantRepositoryRegistrar)
            .GetMethod(nameof(TenantRepositoryRegistrar.RegisterRepositoryFor));
            
        if (openMethod == null)
            throw new InvalidOperationException("RegisterRepositoryFor method not found on TenantRepositoryRegistrar");
            
        var closedMethod = openMethod.MakeGenericMethod(documentType);
            
        closedMethod.Invoke(null, new object?[] { services, collectionName });
    }

    /// <summary>Excludes TDocument from automatic tenant-awareness; call before AddMongoDbMultiTenancy. Returns false if already excluded.</summary>
    public static bool ExcludeFromTenantAwareness<TDocument>() 
        where TDocument : TenantBaseDocument
    {
        return ExcludedDocumentTypes.Add(typeof(TDocument));
    }

    /// <summary>Excludes the types from automatic tenant-awareness; call before AddMongoDbMultiTenancy.</summary>
    public static void ExcludeFromTenantAwareness(params Type[] documentTypes)
    {
        foreach (var type in documentTypes)
        {
            if (type.IsSubclassOf(typeof(TenantBaseDocument)))
            {
                ExcludedDocumentTypes.Add(type);
            }
        }
    }

    /// <summary>Excludes TDocument from collection creation during provisioning; call before provisioning tenants. Returns false if already excluded.</summary>
    public static bool ExcludeFromCollectionCreation<TDocument>() 
        where TDocument : TenantBaseDocument
    {
        return ExcludedCollectionTypes.Add(typeof(TDocument));
    }

    /// <summary>Excludes the types from collection creation during provisioning; call before provisioning tenants.</summary>
    public static void ExcludeFromCollectionCreation(params Type[] documentTypes)
    {
        foreach (var type in documentTypes)
        {
            if (type.IsSubclassOf(typeof(TenantBaseDocument)) || type == typeof(TenantBaseDocument))
            {
                ExcludedCollectionTypes.Add(type);
            }
        }
    }

    public static bool ShouldExcludeFromCollectionCreation(Type documentType)
    {
        return ExcludedCollectionTypes.Contains(documentType);
    }

    public static IServiceCollection AddTenantAwareRepository<TDocument>(
        this IServiceCollection services, 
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
            
        return services;
    }
        
    public static IServiceCollection AddTenantAwareRepository<TDocument, TRepository>(
        this IServiceCollection services, 
        string? collectionName = null)
        where TDocument : TenantBaseDocument
        where TRepository : class, IMongoRepository<TDocument>
    {
        services.AddMongoRepository<TDocument, TRepository>(collectionName);
            
        services.AddScoped<IMongoRepository<TDocument>>(sp =>
        {
            var baseRepository = sp.GetRequiredService<TRepository>();
                
            var tenantAccessor = sp.GetRequiredService<ITenantAccessor>();
                
            var logger = sp.GetRequiredService<ILogger<TenantAwareRepository<TDocument>>>();
                
            return new TenantAwareRepository<TDocument>(baseRepository, tenantAccessor, logger);
        });
            
        services.AddScoped<TRepository>();
            
        return services;
    }

    public static IServiceCollection AddNonTenantAwareRepository<TDocument>(
        this IServiceCollection services,
        string? collectionName = null)
        where TDocument : TenantBaseDocument
    {
        services.AddMongoRepository<TDocument>(collectionName);
        return services;
    }
        
    /// <summary>Must be registered after UseAuthentication.</summary>
    public static IApplicationBuilder UseTenantResolution(this IApplicationBuilder app)
    {
        return app.UseMiddleware<TenantResolutionMiddleware>(new TenantResolutionOptions());
    }
        
    /// <summary>Must be registered after UseAuthentication.</summary>
    public static IApplicationBuilder UseTenantResolution(
        this IApplicationBuilder app, 
        Action<TenantResolutionOptions> configure)
    {
        var options = new TenantResolutionOptions();
        configure(options);
            
        return app.UseMiddleware<TenantResolutionMiddleware>(options);
    }
}