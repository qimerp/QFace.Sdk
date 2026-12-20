namespace QFace.Sdk.Kafka.Models;

public interface ITopLevelActors
{
    IActorRef GetActor<T>(string name = "") where T : BaseActor;
}

public class TopLevelActorsWrapper : ITopLevelActors
{
    public IActorRef GetActor<T>(string name = "") where T : BaseActor
    {
        return TopLevelActors.GetActor<T>(name);
    }
}
