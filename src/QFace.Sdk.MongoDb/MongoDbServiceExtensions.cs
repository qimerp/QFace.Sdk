namespace QFace.Sdk.MongoDb;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;

public static class MongoDbServiceExtensions
{

    /// <summary>When assembliesToScan is given, repositories in those assemblies are registered automatically.</summary>
    public static IServiceCollection AddMongoDb(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = "MongoDb",
        Assembly[]? assembliesToScan = null)
    {
        services.Configure<MongoDbOptions>(configuration.GetSection(sectionName));

        services.AddSingleton<IMongoDbClientFactory, MongoDbClientFactory>();
        services.AddSingleton<ICollectionNamingService, CollectionNamingService>();

        services.AddSingleton<IMongoClient>(sp => sp.GetRequiredService<IMongoDbClientFactory>().GetClient());
        services.AddSingleton<IMongoDatabase>(sp => sp.GetRequiredService<IMongoDbClientFactory>().GetDatabase());

        ConfigureConventions();

        if (assembliesToScan != null)
        {
            ScanAndRegisterRepositories(services, assembliesToScan);
        }

        return services;
    }

    /// <summary>When assembliesToScan is given, repositories in those assemblies are registered automatically.</summary>
    public static IServiceCollection AddMongoDb(
        this IServiceCollection services,
        string connectionString,
        string databaseName,
        Assembly[]? assembliesToScan = null)
    {
        var options = new MongoDbOptions
        {
            ConnectionString = connectionString,
            DatabaseName = databaseName
        };

        services.Configure<MongoDbOptions>(opt =>
        {
            opt.ConnectionString = options.ConnectionString;
            opt.DatabaseName = options.DatabaseName;
        });

        services.AddSingleton<IMongoDbClientFactory, MongoDbClientFactory>();
        services.AddSingleton<ICollectionNamingService, CollectionNamingService>();

        services.AddSingleton<IMongoClient>(sp => sp.GetRequiredService<IMongoDbClientFactory>().GetClient());
        services.AddSingleton<IMongoDatabase>(sp => sp.GetRequiredService<IMongoDbClientFactory>().GetDatabase());

        ConfigureConventions();

        if (assembliesToScan != null)
        {
            ScanAndRegisterRepositories(services, assembliesToScan);
        }

        return services;
    }


    

    public static IServiceCollection AddMongoRepositoryWithConnection<TDocument, TRepository>(
        this IServiceCollection services,
        string connectionString,
        string databaseName,
        string? collectionName = null)
        where TDocument : BaseDocument
        where TRepository : class, IMongoRepository<TDocument>
    {
        ConfigureConventions();

        if (string.IsNullOrEmpty(collectionName))
        {
            services.AddScoped<IMongoRepository<TDocument>, TRepository>(sp =>
            {
                var namingService = sp.GetRequiredService<ICollectionNamingService>();
                var logger = sp.GetRequiredService<ILogger<TRepository>>();

                var client = new MongoClient(connectionString);
                var database = client.GetDatabase(databaseName);

                var resolvedName = namingService.GetCollectionName<TDocument>();
                return (TRepository)Activator.CreateInstance(
                    typeof(TRepository),
                    database,
                    resolvedName,
                    logger);
            });
        }
        else
        {
            services.AddScoped<IMongoRepository<TDocument>, TRepository>(sp =>
            {
                var logger = sp.GetRequiredService<ILogger<TRepository>>();

                var client = new MongoClient(connectionString);
                var database = client.GetDatabase(databaseName);

                return (TRepository)Activator.CreateInstance(
                    typeof(TRepository),
                    database,
                    collectionName,
                    logger);
            });
        }

        services.AddScoped<TRepository>(sp => (TRepository)sp.GetRequiredService<IMongoRepository<TDocument>>());

        return services;
    }

    public static IServiceCollection AddMongoRepositoryWithConnection<TDocument>(
        this IServiceCollection services,
        string connectionString,
        string databaseName,
        string? collectionName = null)
        where TDocument : BaseDocument
    {
        return services.AddMongoRepositoryWithConnection<TDocument, MongoRepository<TDocument>>(
            connectionString,
            databaseName,
            collectionName);
    }

    public static IServiceCollection AddMongoRepositoryWithConnection<TDocument, TRepository>(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName,
        string? collectionName = null)
        where TDocument : BaseDocument
        where TRepository : class, IMongoRepository<TDocument>
    {
        var options = new MongoDbOptions();
        configuration.GetSection(sectionName).Bind(options);

        if (string.IsNullOrEmpty(options.ConnectionString))
        {
            throw new InvalidOperationException($"MongoDB connection string not found in configuration section '{sectionName}'");
        }

        if (string.IsNullOrEmpty(options.DatabaseName))
        {
            throw new InvalidOperationException($"MongoDB database name not found in configuration section '{sectionName}'");
        }

        return services.AddMongoRepositoryWithConnection<TDocument, TRepository>(
            options.ConnectionString,
            options.DatabaseName,
            collectionName);
    }

    public static IServiceCollection AddMongoRepositoryWithConnection<TDocument>(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName,
        string? collectionName = null)
        where TDocument : BaseDocument
    {
        return services.AddMongoRepositoryWithConnection<TDocument, MongoRepository<TDocument>>(
            configuration,
            sectionName,
            collectionName);
    }

    
    

    public static IServiceCollection AddMongoRepository<TDocument, TRepository>(
        this IServiceCollection services,
        string? collectionName = null)
        where TDocument : BaseDocument
        where TRepository : class, IMongoRepository<TDocument>
    {
        if (string.IsNullOrEmpty(collectionName))
        {
            services.AddScoped<IMongoRepository<TDocument>, TRepository>(sp =>
            {
                var database = sp.GetRequiredService<IMongoDatabase>();
                var namingService = sp.GetRequiredService<ICollectionNamingService>();
                var logger = sp.GetRequiredService<ILogger<TRepository>>();

                var resolvedName = namingService.GetCollectionName<TDocument>();
                return (TRepository)Activator.CreateInstance(
                    typeof(TRepository),
                    database,
                    resolvedName,
                    logger);
            });
        }
        else
        {
            services.AddScoped<IMongoRepository<TDocument>, TRepository>(sp =>
            {
                var database = sp.GetRequiredService<IMongoDatabase>();
                var logger = sp.GetRequiredService<ILogger<TRepository>>();

                return (TRepository)Activator.CreateInstance(
                    typeof(TRepository),
                    database,
                    collectionName,
                    logger);
            });
        }

        services.AddScoped<TRepository>(sp => (TRepository)sp.GetRequiredService<IMongoRepository<TDocument>>());

        return services;
    }

    public static IServiceCollection AddMongoRepository<TDocument>(
        this IServiceCollection services,
        string? collectionName = null)
        where TDocument : BaseDocument
    {
        return services.AddMongoRepository<TDocument, MongoRepository<TDocument>>(collectionName);
    }



    private static void ScanAndRegisterRepositories(IServiceCollection services, Assembly[]? assemblies)
    {
        if (assemblies == null || assemblies.Length == 0)
        {
            return;
        }

        var documentTypes = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract && typeof(BaseDocument).IsAssignableFrom(t))
            .ToList();

        var repositoryTypes = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract && IsMongoRepository(t))
            .ToList();

        var repositoryTypesByDocumentType = new Dictionary<Type, Type>();
        foreach (var repositoryType in repositoryTypes)
        {
            var documentType = GetDocumentType(repositoryType);
            if (!repositoryTypesByDocumentType.TryGetValue(documentType, out var existingType) ||
                existingType.IsAssignableFrom(repositoryType))
            {
                repositoryTypesByDocumentType[documentType] = repositoryType;
            }
        }

        foreach (var documentType in documentTypes)
        {
            if (repositoryTypesByDocumentType.TryGetValue(documentType, out var customRepositoryType))
            {
                RegisterRepositoryWithType(services, documentType, customRepositoryType);
            }
            else
            {
                RegisterDefaultRepository(services, documentType);
            }
        }
    }


    private static void RegisterRepositoryWithType(
        IServiceCollection services,
        Type documentType,
        Type repositoryType)
    {
        var method = typeof(MongoDbServiceExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .First(m => m.Name == nameof(AddMongoRepository) &&
                        m.GetGenericArguments().Length == 2);

        var genericMethod = method.MakeGenericMethod(documentType, repositoryType);

        genericMethod.Invoke(null, new object[] { services, null });
    }

    private static void RegisterDefaultRepository(IServiceCollection services, Type documentType)
    {
        var method = typeof(MongoDbServiceExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .First(m => m.Name == nameof(AddMongoRepository) &&
                        m.GetGenericArguments().Length == 1);

        var genericMethod = method.MakeGenericMethod(documentType);

        genericMethod.Invoke(null, new object[] { services, null });
    }

    private static bool IsMongoRepository(Type type)
    {
        foreach (var interfaceType in type.GetInterfaces())
        {
            if (interfaceType.IsGenericType &&
                interfaceType.GetGenericTypeDefinition() == typeof(IMongoRepository<>))
            {
                return true;
            }
        }

        return false;
    }

    private static Type GetDocumentType(Type repositoryType)
    {
        var mongoRepositoryInterface = repositoryType.GetInterfaces()
            .First(i => i.IsGenericType &&
                        i.GetGenericTypeDefinition() == typeof(IMongoRepository<>));

        return mongoRepositoryInterface.GetGenericArguments()[0];
    }



    private static void ConfigureConventions()
    {
        try
        {
            BsonSerializer.RegisterIdGenerator(typeof(string), StringObjectIdGenerator.Instance);
        }
        catch (BsonSerializationException)
        {
            // Already registered; there is no API to check first.
        }

        var pack = new ConventionPack
        {
            new CamelCaseElementNameConvention(),
            new EnumRepresentationConvention(BsonType.String),
            new IgnoreExtraElementsConvention(true),
            new IgnoreIfNullConvention(true)
        };

        ConventionRegistry.Register("QFace.Sdk.MongoDb Conventions", pack, t => true);
    }

    
    
    
}