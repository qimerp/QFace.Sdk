namespace QFace.Sdk.ActorSystems;

public static class ActorSystemExtensions
{
    public static IServiceCollection AddActorSystem(
        this IServiceCollection services,
        Assembly[] assemblies,
        Action<ActorConfig>? configure = null,
        bool addLifecycle = false)
    {
        if (assemblies == null || assemblies.Length == 0)
        {
            throw new ArgumentException("At least one assembly must be provided for actor discovery", nameof(assemblies));
        }
        
        services.AddScoped<IActorService, ActorService>();
        
        var actorConfig = new ActorConfig();
        configure?.Invoke(actorConfig);
        
        DiscoverActors(assemblies, actorConfig);
        
        var actorSystemName = !string.IsNullOrEmpty(actorConfig.SystemName) 
            ? actorConfig.SystemName 
            : GetDefaultSystemName();
        
        services.AddSingleton(sp =>
        {
            var actorSystemSetup = BootstrapSetup
                .Create()
                .And(DependencyResolverSetup
                    .Create(sp));

            var actorSystem = Akka.Actor.ActorSystem
                .Create(actorSystemName, actorSystemSetup);
            
            foreach (var actorType in actorConfig.ActorTypes)
            {
                var type = Type.GetType(actorType.Key) ?? 
                           AppDomain.CurrentDomain.GetAssemblies()
                              .SelectMany(a => a.GetTypes())
                              .FirstOrDefault(t => t.FullName == actorType.Key || t.Name == actorType.Key);
                
                if (type != null && typeof(BaseActor).IsAssignableFrom(type))
                {
                    var config = actorType.Value;
                    
                    var registerMethod = config.UseRouter
                        ? typeof(TopLevelActors).GetMethod(nameof(TopLevelActors.RegisterActorWithRouter))
                        : typeof(TopLevelActors).GetMethod(nameof(TopLevelActors.RegisterActor));
                    
                    if (registerMethod != null)
                    {
                        var genericMethod = registerMethod.MakeGenericMethod(type);
                        
                        if (config.UseRouter)
                        {
                            genericMethod.Invoke(null, new object[] { actorSystem, config.NumberOfInstances, config.UpperBound, "" });
                        }
                        else
                        {
                            genericMethod.Invoke(null, new object[] { actorSystem, "" });
                        }
                    }
                }
            }
            
            return actorSystem;
        });
        
        if (addLifecycle)
        {
            services.AddHostedService<ActorSystemHostedService>();
        }

        return services;
        
        static string GetDefaultSystemName()
        {
            return Regex.Replace(Assembly.GetEntryAssembly()?.GetName().Name ?? "ActorSystem",
                @"[^a-zA-Z\s]+", "");
        }
    }
    
    public static IServiceCollection AddActorSystemWithLifecycle(
        this IServiceCollection services,
        Assembly[] assemblies,
        Action<ActorConfig>? configure = null)
    {
        return services.AddActorSystem(assemblies, configure, true);
    }
    
    public static IHost UseActorSystem(this IHost app)
    {
        var actorSystem = app.Services.GetRequiredService<ActorSystem>();
        
        if (actorSystem == null)
        {
            throw new InvalidOperationException("Actor system not registered. Make sure to call AddActorSystem first.");
        }
        
        return app;
    }
    
    private static void DiscoverActors(Assembly[] assemblies, ActorConfig actorConfig)
    {
        foreach (var assembly in assemblies)
        {
            var actorTypes = assembly.GetTypes()
                .Where(t => !t.IsAbstract && !t.IsInterface && typeof(BaseActor).IsAssignableFrom(t));
                
            foreach (var actorType in actorTypes)
            {
                if (actorConfig.ActorTypes.ContainsKey(actorType.FullName ?? actorType.Name))
                {
                    continue;
                }
                
                actorConfig.ActorTypes[actorType.FullName ?? actorType.Name] = new ActorTypeConfig
                {
                    TypeName = actorType.FullName ?? actorType.Name,
                    NumberOfInstances = 1,
                    UpperBound = 10,
                    UseRouter = false
                };
            }
        }
    }
}