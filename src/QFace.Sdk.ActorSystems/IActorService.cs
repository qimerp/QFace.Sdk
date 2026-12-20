namespace QFace.Sdk.ActorSystems;

public interface IActorService
{
    void Tell<T>(object message, string name = "") where T : BaseActor;
}