namespace QFace.Sdk.MongoDb.Services;
public interface IMongoDbProvider
{
    /// <summary>Null uses the default database.</summary>
    IMongoDatabase GetDatabase(string databaseName = null);
    
    
    IMongoCollection<TDocument> GetCollection<TDocument>(string collectionName, string databaseName = null) where TDocument : BaseDocument;
    
   }
