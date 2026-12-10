using QFace.Sdk.ActorSystems.Coordinator;

namespace QFace.Sdk.ActorSystems
{
    public static class CoordinatorExtensions
    {
        public static ActorConfig AddCoordinator<TCoordinator, TWorker>(
            this ActorConfig config,
            int workerInstances = 5,
            int workerUpperBound = 20,
            bool useRouterForWorkers = true)
            where TCoordinator : CoordinatorActor
            where TWorker : WorkerActor
        {
            config.AddActorType<TCoordinator>(
                numberOfInstances: 1,
                upperBound: 1,
                useRouter: false);
            
            config.AddActorType<TWorker>(
                numberOfInstances: workerInstances,
                upperBound: workerUpperBound,
                useRouter: useRouterForWorkers);
            
            return config;
        }
        
        public static IServiceCollection AddCoordinatorService<TService, TCoordinator, TWorker>(
            this IServiceCollection services,
            Assembly[] assemblies,
            Action<ActorConfig>? configure = null)
            where TService : CoordinatorBackgroundService<TCoordinator>
            where TCoordinator : CoordinatorActor
            where TWorker : WorkerActor
        {
            services.AddActorSystemWithLifecycle(assemblies, config =>
            {
                config.AddCoordinator<TCoordinator, TWorker>();
                
                configure?.Invoke(config);
            });
            
            services.AddHostedService<TService>();
            
            return services;
        }
        
        public static IServiceCollection AddCoordinatorService<TService, TCoordinator, TWorker>(
            this IServiceCollection services)
            where TService : CoordinatorBackgroundService<TCoordinator>
            where TCoordinator : CoordinatorActor
            where TWorker : WorkerActor
        {
            var assemblies = new Assembly[]
            {
                Assembly.GetEntryAssembly()!,
                typeof(TService).Assembly
            };
            
            return services.AddCoordinatorService<TService, TCoordinator, TWorker>(assemblies);
        }
    }
}