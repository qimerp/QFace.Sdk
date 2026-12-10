namespace QFace.Sdk.ActorSystems.QFace.ActorSystem.Sdk;

public class ActorService : IActorService
{
    public void Tell<T>(object message, string name = "") where T : BaseActor
    {
        TopLevelActors.GetActor<T>(name)
            .Tell(message);
    }
}