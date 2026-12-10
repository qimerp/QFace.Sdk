namespace QFace.Sdk.ActorSystems;

public class ActorConfig
{
    public string SystemName { get; set; } = "DefaultActorSystem";

    public Dictionary<string, ActorTypeConfig> ActorTypes { get; } = new();

    public ActorConfig AddActorType<T>(int numberOfInstances = 1, int upperBound = 10, bool useRouter = false) where T : BaseActor
    {
        var typeName = typeof(T).FullName ?? typeof(T).Name;
        
        ActorTypes[typeName] = new ActorTypeConfig
        {
            TypeName = typeName,
            NumberOfInstances = numberOfInstances,
            UpperBound = upperBound,
            UseRouter = useRouter
        };
        
        return this;
    }
}


public class ActorTypeConfig
{
    public string TypeName { get; set; } = string.Empty;
    
    public int NumberOfInstances { get; set; } = 1;
    
    public int UpperBound { get; set; } = 10;
    
    public bool UseRouter { get; set; } = false;
}