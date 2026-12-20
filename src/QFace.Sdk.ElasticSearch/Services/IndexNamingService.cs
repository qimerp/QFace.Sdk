using System.Reflection;
using Microsoft.Extensions.Options;
using QFace.Sdk.Elasticsearch.Options;
using QFace.Sdk.Elasticsearch.Models;

namespace QFace.Sdk.Elasticsearch.Services;

public class IndexNamingService : IIndexNamingService
{
    private readonly IndexNamingOptions _options;
    private readonly string _defaultPrefix;
    
    public IndexNamingService(IOptions<ElasticsearchOptions> options)
    {
        _options = options.Value.IndexNaming;
        _defaultPrefix = options.Value.DefaultIndexPrefix;
    }
    
    public string GetIndexName<T>() where T : class
    {
        var typeName = typeof(T).Name;
        
        if (!_options.UseTypeNameAsDefault)
        {
            var attribute = typeof(T).GetCustomAttributes(typeof(ElasticsearchTypeAttribute), true)
                .FirstOrDefault() as ElasticsearchTypeAttribute;
                
            if (attribute != null && !string.IsNullOrEmpty(attribute.Name))
            {
                typeName = attribute.Name;
            }
        }
        
        return GetIndexName(typeName);
    }
    
    public string GetIndexName(string typeName)
    {
        var cleanName = typeName;
        if (cleanName.EndsWith("Document"))
        {
            cleanName = cleanName.Substring(0, cleanName.Length - 8);
        }
        else if (cleanName.EndsWith("Index"))
        {
            cleanName = cleanName.Substring(0, cleanName.Length - 5);
        }
        
        var indexName = _options.Strategy.ToLowerInvariant() switch
        {
            "lowercase" => cleanName.ToLowerInvariant(),
            "prefixedlowercase" => $"{GetPrefix()}{cleanName.ToLowerInvariant()}",
            _ => cleanName
        };
        
        return indexName;
    }
    
    public string GetTimeBasedIndexName<T>(DateTime date, string format = "yyyy.MM") where T : class
    {
        var baseIndexName = GetIndexName<T>();
        return $"{baseIndexName}-{date.ToString(format)}";
    }
    
    public string GetIndexAlias<T>() where T : class
    {
        return GetIndexName<T>();
    }
    
    private string GetPrefix()
    {
        if (string.IsNullOrEmpty(_defaultPrefix))
        {
            return _options.IncludeEnvironmentName ? $"{_options.EnvironmentName}-" : string.Empty;
        }
        
        return _options.IncludeEnvironmentName 
            ? $"{_defaultPrefix}-{_options.EnvironmentName}-" 
            : $"{_defaultPrefix}-";
    }
}