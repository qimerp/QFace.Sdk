namespace QFace.Sdk.MongoDb.Services;

public class CollectionNamingService : ICollectionNamingService
{
    private readonly CollectionNamingOptions _options;
    
    public CollectionNamingService(IOptions<MongoDbOptions> options)
    {
        _options = options.Value.CollectionNaming;
    }
    
    public string GetCollectionName<T>()
    {
        return GetCollectionName(typeof(T).Name);
    }
    
    public string GetCollectionName(string typeName)
    {
        var cleanName = typeName;
        if (cleanName.EndsWith("Document"))
        {
            cleanName = cleanName.Substring(0, cleanName.Length - 8);
        }
        
        var collectionName = _options.Strategy.ToLowerInvariant() switch
        {
            "plural" => Pluralize(cleanName),
            "camelcase" => ToCamelCase(cleanName),
            "pluralcamelcase" => ToCamelCase(Pluralize(cleanName)),
            _ => cleanName
        };
        
        return _options.ForceLowerCase ? collectionName.ToLowerInvariant() : collectionName;
    }
    
    private string ToCamelCase(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }
        
        return char.ToLowerInvariant(value[0]) + value.Substring(1);
    }
    
    private string Pluralize(string word)
    {
        if (string.IsNullOrEmpty(word))
        {
            return word;
        }
        
        if (word.EndsWith("y", StringComparison.OrdinalIgnoreCase))
        {
            if (word.Length > 1 && !IsVowel(word[word.Length - 2]))
            {
                return word.Substring(0, word.Length - 1) + "ies";
            }
        }
        
        if (word.EndsWith("s", StringComparison.OrdinalIgnoreCase) || 
            word.EndsWith("x", StringComparison.OrdinalIgnoreCase) || 
            word.EndsWith("z", StringComparison.OrdinalIgnoreCase) || 
            word.EndsWith("ch", StringComparison.OrdinalIgnoreCase) || 
            word.EndsWith("sh", StringComparison.OrdinalIgnoreCase))
        {
            return word + "es";
        }
        
        return word + "s";
    }
    
    private bool IsVowel(char c)
    {
        return "aeiou".Contains(char.ToLowerInvariant(c));
    }
}

public interface ICollectionNamingService
{
    string GetCollectionName<T>();
    
    string GetCollectionName(string typeName);
}