using Microsoft.Extensions.Logging;

namespace QFace.Sdk.ActorSystems.Coordinator;

public abstract class CoordinatorBackgroundService<TCoordinator> : BackgroundService 
    where TCoordinator : CoordinatorActor
{
    protected readonly ILogger _logger;
    protected readonly ActorSystem _actorSystem;
    protected IActorRef? _coordinatorActor;

    protected CoordinatorBackgroundService(
        ILogger logger,
        ActorSystem actorSystem)
    {
        _logger = logger;
        _actorSystem = actorSystem;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[{ServiceName}] Starting coordinator background service", GetType().Name);

        try
        {
            _coordinatorActor = CreateCoordinatorActor();

            _coordinatorActor.Tell(new CoordinationMessages.Initialize());

            await StartProcessingAsync(stoppingToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{ServiceName}] Error in background service", GetType().Name);
            throw;
        }
    }

    protected virtual IActorRef CreateCoordinatorActor()
    {
        return _actorSystem.ActorOf(
            DependencyResolver
                .For(_actorSystem)
                .Props<TCoordinator>(),
            $"coordinator-{typeof(TCoordinator).Name.ToLower()}-{Guid.NewGuid():N}");
    }

    protected abstract Task StartProcessingAsync(CancellationToken stoppingToken);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("[{ServiceName}] Stopping coordinator background service", GetType().Name);
            
        try
        {
            await OnStoppingAsync(cancellationToken);
                
            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Expected during cancellation
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{ServiceName}] Error during service shutdown", GetType().Name);
        }
            
        await base.StopAsync(cancellationToken);
    }

    protected virtual Task OnStoppingAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
        
    protected void SendWork(object workItem, IActorRef? respondTo = null)
    {
        if (_coordinatorActor == null)
        {
            throw new InvalidOperationException("Coordinator actor not initialized");
        }
            
        _coordinatorActor.Tell(new CoordinationMessages.DistributeWork(workItem)
        {
            RespondTo = respondTo
        });
    }
}