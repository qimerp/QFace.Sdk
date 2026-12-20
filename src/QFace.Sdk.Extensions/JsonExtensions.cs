using Newtonsoft.Json;
using System.Text.Json.Serialization;
using JsonSerializer = System.Text.Json.JsonSerializer;
using JsonSerializerOptions = System.Text.Json.JsonSerializerOptions;

namespace QFace.Sdk.Extensions;

public static class JsonExtensions
{
    public static string Serialize<T>(this T value, JsonSerializerOptions? options = null)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        return JsonSerializer.Serialize(value, options ?? DefaultOptions);
    }

    public static T? Deserialize<T>(this string json, JsonSerializerOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new ArgumentNullException(nameof(json));
        return JsonSerializer.Deserialize<T>(json, options ?? DefaultOptions);
    }

    public static string SerializeWithNewtonsoft<T>(this T value, JsonSerializerSettings? settings = null)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        return JsonConvert.SerializeObject(value, settings ?? DefaultNewtonsoftSettings);
    }

    public static T? DeserializeWithNewtonsoft<T>(this string json, JsonSerializerSettings? settings = null)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new ArgumentNullException(nameof(json));
        return JsonConvert.DeserializeObject<T>(json, settings ?? DefaultNewtonsoftSettings);
    }

    private static readonly JsonSerializerOptions DefaultOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerSettings DefaultNewtonsoftSettings = new()
    {
        Formatting = Formatting.Indented,
        NullValueHandling = NullValueHandling.Ignore,
        ReferenceLoopHandling = ReferenceLoopHandling.Ignore
    };
    
    public static bool TryDeserialize<T>(this string json, out T? result)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            result = default;
            return false;
        }

        try
        {
            result = JsonSerializer.Deserialize<T>(json, DefaultOptions);
            return true;
        }
        catch
        {
            result = default;
            return false;
        }
    }
    
    public static T? DeepClone<T>(this T source)
    {
        if (source == null) return default;
        
        var json = JsonSerializer.Serialize(source, DefaultOptions);
        return JsonSerializer.Deserialize<T>(json, DefaultOptions);
    }
}