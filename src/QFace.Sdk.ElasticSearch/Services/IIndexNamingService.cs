namespace QFace.Sdk.Elasticsearch.Services;

public interface IIndexNamingService
{
    string GetIndexName<T>() where T : class;
    
    string GetIndexName(string typeName);
    
    string GetTimeBasedIndexName<T>(DateTime date, string format = "yyyy.MM") where T : class;
    
    string GetIndexAlias<T>() where T : class;
}