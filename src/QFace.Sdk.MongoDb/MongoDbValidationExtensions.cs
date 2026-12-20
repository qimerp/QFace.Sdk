namespace QFace.Sdk.MongoDb;

public static class MongoDbValidationExtensions
{
    /// <summary>Call during service registration, before the application is built.</summary>
    public static IServiceCollection ValidateMongoRepositories(this IServiceCollection services)
    {
        var entryAssembly = Assembly.GetEntryAssembly();
        var methods = new List<MethodInfo>();
        
        if (entryAssembly != null)
        {
            methods.AddRange(entryAssembly.GetTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                .Where(m => m.GetParameters().Any(p => 
                    p.ParameterType.IsGenericType && 
                    p.ParameterType.GetGenericTypeDefinition() == typeof(IMongoRepository<>))));
        }
        
        methods.AddRange(AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => t.Name.EndsWith("Controller"))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            .Where(m => m.GetParameters().Any(p => 
                p.ParameterType.IsGenericType && 
                p.ParameterType.GetGenericTypeDefinition() == typeof(IMongoRepository<>))));
        
        var missingRepositories = new Dictionary<Type, Dictionary<Type, List<MethodInfo>>>();
        
        foreach (var method in methods)
        {
            var parameters = method.GetParameters();
            foreach (var param in parameters)
            {
                var paramType = param.ParameterType;
                if (paramType.IsGenericType && 
                    paramType.GetGenericTypeDefinition() == typeof(IMongoRepository<>))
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
            var errorMessage = new System.Text.StringBuilder("Missing MongoDB repository registrations detected:\n\n");
            
            errorMessage.AppendLine("To fix this, you have two options:\n");
            
            errorMessage.AppendLine("OPTION 1: Register specific repositories:");
            foreach (var entry in missingRepositories)
            {
                foreach (var docEntry in entry.Value)
                {
                    var documentType = docEntry.Key;
                    errorMessage.AppendLine($"  services.AddMongoRepository<{documentType.Name}>();");
                }
            }
            
            errorMessage.AppendLine("\nOPTION 2: Use assembly scanning (recommended):");
            errorMessage.AppendLine("  builder.Services.AddMongoDb(");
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
                        if (methodName.Contains("<") && methodName.Contains(">"))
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