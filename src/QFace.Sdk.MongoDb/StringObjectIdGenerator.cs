namespace QFace.Sdk.MongoDb;
public class StringObjectIdGenerator : IIdGenerator
{
    private static readonly StringObjectIdGenerator _instance = new();
    
    public static StringObjectIdGenerator Instance => _instance;
    
    public object GenerateId(object container, object document)
    {
        return ObjectId.GenerateNewId().ToString();
    }
    
    public bool IsEmpty(object id)
    {
        return id == null || string.IsNullOrEmpty(id.ToString());
    }
}