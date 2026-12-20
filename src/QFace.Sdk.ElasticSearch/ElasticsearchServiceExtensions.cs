using QFace.Sdk.Elasticsearch.Repositories;
using QFace.Sdk.Elasticsearch.Services;

namespace QFace.Sdk.Elasticsearch;

using System;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenSearch.Client;

public static class ElasticsearchServiceExtensions
{

    /// <summary>When assembliesToScan is given, repositories in those assemblies are registered automatically.</summary>
    public static IServiceCollection AddElasticsearch(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = "Elasticsearch",
        Assembly[] assembliesToScan = null)
    {
        services.Configure<ElasticsearchOptions>(configuration.GetSection(sectionName));

        services.AddSingleton<IElasticsearchClientFactory, ElasticsearchClientFactory>();
        services.AddSingleton<IIndexNamingService, IndexNamingService>();

        services.AddSingleton<IOpenSearchClient>(sp => 
            sp.GetRequiredService<IElasticsearchClientFactory>().GetClient());

        if (assembliesToScan != null)
        {
            ScanAndRegisterRepositories(services, assembliesToScan);
        }

        return services;
    }

    /// <summary>When assembliesToScan is given, repositories in those assemblies are registered automatically.</summary>
    public static IServiceCollection AddElasticsearch(
        this IServiceCollection services,
        string nodeUrls,
        string defaultIndexPrefix,
        Assembly[] assembliesToScan = null)
    {
        var options = new ElasticsearchOptions
        {
            NodeUrls = nodeUrls,
            DefaultIndexPrefix = defaultIndexPrefix
        };

        services.Configure<ElasticsearchOptions>(opt =>
        {
            opt.NodeUrls = options.NodeUrls;
            opt.DefaultIndexPrefix = options.DefaultIndexPrefix;
        });

        services.AddSingleton<IElasticsearchClientFactory, ElasticsearchClientFactory>();
        services.AddSingleton<IIndexNamingService, IndexNamingService>();

        services.AddSingleton<IOpenSearchClient>(sp => 
            sp.GetRequiredService<IElasticsearchClientFactory>().GetClient());

        if (assembliesToScan != null)
        {
            ScanAndRegisterRepositories(services, assembliesToScan);
        }

        return services;
    }



    /// <summary>Default lifetime is Scoped; use Singleton when the repository is resolved from the actor system.</summary>
    public static IServiceCollection AddElasticsearchRepository<TDocument, TRepository>(
        this IServiceCollection services,
        string indexName = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TDocument : EsBaseDocument
        where TRepository : class, IElasticsearchRepository<TDocument>
    {
        Func<IServiceProvider, TRepository> factory;

        if (string.IsNullOrEmpty(indexName))
        {
            factory = sp =>
            {
                var client = sp.GetRequiredService<IOpenSearchClient>();
                var namingService = sp.GetRequiredService<IIndexNamingService>();
                var logger = sp.GetRequiredService<ILogger<TRepository>>();

                var resolvedName = namingService.GetIndexName<TDocument>();
                return (TRepository)Activator.CreateInstance(
                    typeof(TRepository),
                    client,
                    resolvedName,
                    logger);
            };
        }
        else
        {
            factory = sp =>
            {
                var client = sp.GetRequiredService<IOpenSearchClient>();
                var logger = sp.GetRequiredService<ILogger<TRepository>>();

                return (TRepository)Activator.CreateInstance(
                    typeof(TRepository),
                    client,
                    indexName,
                    logger);
            };
        }

        var descriptor = new ServiceDescriptor(
            typeof(IElasticsearchRepository<TDocument>),
            factory,
            lifetime);
        services.Add(descriptor);

        var concreteDescriptor = new ServiceDescriptor(
            typeof(TRepository),
            sp => (TRepository)sp.GetRequiredService<IElasticsearchRepository<TDocument>>(),
            lifetime);
        services.Add(concreteDescriptor);

        return services;
    }

    /// <summary>Default lifetime is Scoped; use Singleton when the repository is resolved from the actor system.</summary>
    public static IServiceCollection AddElasticsearchRepository<TDocument>(
        this IServiceCollection services,
        string indexName = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TDocument : EsBaseDocument
    {
        return services.AddElasticsearchRepository<TDocument, ElasticsearchRepository<TDocument>>(indexName, lifetime);
    }



    public static IServiceCollection AddTimeBasedElasticsearchRepository<TDocument, TRepository>(
        this IServiceCollection services,
        string dateFormat = "yyyy.MM")
        where TDocument : EsBaseDocument
        where TRepository : class, IElasticsearchRepository<TDocument>
    {
        services.AddScoped<IElasticsearchRepository<TDocument>, TRepository>(sp =>
        {
            var client = sp.GetRequiredService<IOpenSearchClient>();
            var namingService = sp.GetRequiredService<IIndexNamingService>();
            var logger = sp.GetRequiredService<ILogger<TRepository>>();

            var indexName = namingService.GetTimeBasedIndexName<TDocument>(DateTime.UtcNow, dateFormat);
            return (TRepository)Activator.CreateInstance(
                typeof(TRepository),
                client,
                indexName,
                logger);
        });

        services.AddScoped<TRepository>(sp => 
            (TRepository)sp.GetRequiredService<IElasticsearchRepository<TDocument>>());

        return services;
    }

    public static IServiceCollection AddTimeBasedElasticsearchRepository<TDocument>(
        this IServiceCollection services,
        string dateFormat = "yyyy.MM")
        where TDocument : EsBaseDocument
    {
        return services.AddTimeBasedElasticsearchRepository<TDocument, ElasticsearchRepository<TDocument>>(dateFormat);
    }



    private static void ScanAndRegisterRepositories(IServiceCollection services, Assembly[] assemblies)
    {
        if (assemblies == null || assemblies.Length == 0)
        {
            return;
        }

        var documentTypes = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract && typeof(EsBaseDocument).IsAssignableFrom(t))
            .ToList();

        var repositoryTypes = assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract && IsElasticsearchRepository(t))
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
        var method = typeof(ElasticsearchServiceExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .First(m => m.Name == nameof(AddElasticsearchRepository) &&
                        m.GetGenericArguments().Length == 2);

        var genericMethod = method.MakeGenericMethod(documentType, repositoryType);

        genericMethod.Invoke(null, new object[] { services, null });
    }

    private static void RegisterDefaultRepository(IServiceCollection services, Type documentType)
    {
        var method = typeof(ElasticsearchServiceExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .First(m => m.Name == nameof(AddElasticsearchRepository) &&
                        m.GetGenericArguments().Length == 1);

        var genericMethod = method.MakeGenericMethod(documentType);

        genericMethod.Invoke(null, new object[] { services, null });
    }

    private static bool IsElasticsearchRepository(Type type)
    {
        foreach (var interfaceType in type.GetInterfaces())
        {
            if (interfaceType.IsGenericType &&
                interfaceType.GetGenericTypeDefinition() == typeof(IElasticsearchRepository<>))
            {
                return true;
            }
        }

        return false;
    }

    private static Type GetDocumentType(Type repositoryType)
    {
        var esRepositoryInterface = repositoryType.GetInterfaces()
            .First(i => i.IsGenericType &&
                        i.GetGenericTypeDefinition() == typeof(IElasticsearchRepository<>));

        return esRepositoryInterface.GetGenericArguments()[0];
    }



    /// <summary>Call during service registration, before the application is built.</summary>
    public static IServiceCollection ValidateElasticsearchRepositories(this IServiceCollection services)
    {
        var entryAssembly = Assembly.GetEntryAssembly();
        var methods = new List<MethodInfo>();
        
        if (entryAssembly != null)
        {
            methods.AddRange(entryAssembly.GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                .Where(m => m.GetParameters().Any(p => 
                    p.ParameterType.IsGenericType && 
                    p.ParameterType.GetGenericTypeDefinition() == typeof(IElasticsearchRepository<>))));
        }
        
        methods.AddRange(AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t.Name.EndsWith("Controller"))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            .Where(m => m.GetParameters().Any(p => 
                p.ParameterType.IsGenericType && 
                p.ParameterType.GetGenericTypeDefinition() == typeof(IElasticsearchRepository<>))));
        
        var missingRepositories = new Dictionary<Type, Dictionary<Type, List<MethodInfo>>>();
        
        foreach (var method in methods)
        {
            var parameters = method.GetParameters();
            foreach (var param in parameters)
            {
                var paramType = param.ParameterType;
                if (paramType.IsGenericType && 
                    paramType.GetGenericTypeDefinition() == typeof(IElasticsearchRepository<>))
                {
                    var documentType = paramType.GetGenericArguments()[0];
                    
                    var isRegistered = services.Any(sd => sd.ServiceType == paramType);
                    
                    if (!isRegistered)
                    {
                        if (!missingRepositories.ContainsKey(paramType))
                        {
                            missingRepositories[paramType] = new Dictionary<Type, List<MethodInfo>>();
                        }
                        
                        if (!missingRepositories[paramType].ContainsKey(documentType))
                        {
                            missingRepositories[paramType][documentType] = new List<MethodInfo>();
                        }
                        
                        missingRepositories[paramType][documentType].Add(method);
                    }
                }
            }
        }
        
        if (missingRepositories.Count > 0)
        {
            var errorMessage = new System.Text.StringBuilder("Missing Elasticsearch repository registrations detected:\n\n");
            
            errorMessage.AppendLine("To fix this, you have two options:\n");
            
            errorMessage.AppendLine("OPTION 1: Register specific repositories:");
            foreach (var entry in missingRepositories)
            {
                foreach (var docEntry in entry.Value)
                {
                    var documentType = docEntry.Key;
                    errorMessage.AppendLine($"  services.AddElasticsearchRepository<{documentType.Name}>();");
                }
            }
            
            errorMessage.AppendLine("\nOPTION 2: Use assembly scanning (recommended):");
            errorMessage.AppendLine("  builder.Services.AddElasticsearch(");
            errorMessage.AppendLine("      builder.Configuration,");
            errorMessage.AppendLine("      assembliesToScan: new[] { Assembly.GetExecutingAssembly() }");
            errorMessage.AppendLine("  );");
            
            errorMessage.AppendLine("\nDetailed missing repository information:");
            foreach (var entry in missingRepositories)
            {
                foreach (var docEntry in entry.Value)
                {
                    var repoType = entry.Key;
                    var documentType = docEntry.Key;
                    var usedInMethods = docEntry.Value;
                    
                    errorMessage.AppendLine($"* {repoType.Name} for {documentType.Name} is not registered but is used in:");
                    foreach (var method in usedInMethods)
                    {
                        var methodName = method.Name;
                        if (methodName.Contains('<') && methodName.Contains('>'))
                        {
                            methodName = methodName.Substring(methodName.IndexOf("<") + 1, 
                                methodName.IndexOf(">") - methodName.IndexOf("<") - 1);
                        }
                        
                        errorMessage.AppendLine($"  - {method.DeclaringType?.Name}.{methodName}");
                    }
                }
            }
            
            throw new InvalidOperationException(errorMessage.ToString());
        }
        
        return services;
    }

}