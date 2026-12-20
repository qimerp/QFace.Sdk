using Microsoft.Extensions.Logging;

namespace QFace.Sdk.ActorSystems.Coordinator;

public abstract class WorkerActor : BaseActor
{
    protected readonly ILogger _logger;

    protected WorkerActor(ILogger logger)
    {
        _logger = logger;
            
        Receive<CoordinationMessages.Ping>(ping => 
        {
            Sender.Tell(new CoordinationMessages.Pong(), Self);
        });
            
        ConfigureHandlers();
    }
        
    protected abstract void ConfigureHandlers();
        
    protected void CompleteWork(object result, Guid workId)
    {
        Sender.Tell(new CoordinationMessages.WorkCompleted(result, workId), Self);
    }
}