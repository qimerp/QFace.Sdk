using Microsoft.Extensions.Logging;

namespace QFace.Sdk.ActorSystems;

public class ActorSystemHostedService : IHostedService
{
    private readonly ILogger<ActorSystemHostedService> _logger;
    private readonly ActorSystem _actorSystem;
    private readonly IHostApplicationLifetime _appLifetime;

    public ActorSystemHostedService(
        ILogger<ActorSystemHostedService> logger,
        ActorSystem actorSystem,
        IHostApplicationLifetime appLifetime)
    {
        _logger = logger;
        _actorSystem = actorSystem;
        _appLifetime = appLifetime;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting actor system '{ActorSystemName}'", _actorSystem.Name);
        
        _appLifetime.ApplicationStopping.Register(() =>
        {
            _logger.LogInformation("Application stopping, initiating actor system shutdown");
        });
        
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping actor system '{ActorSystemName}'", _actorSystem.Name);
        
        try
        {
            return Task.WhenAny(
                _actorSystem.Terminate(),
                Task.Delay(TimeSpan.FromSeconds(5), cancellationToken)
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping actor system");
            return Task.CompletedTask;
        }
    }
}