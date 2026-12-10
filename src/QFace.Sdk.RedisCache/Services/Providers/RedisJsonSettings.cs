using System.Reflection;
using Newtonsoft.Json.Serialization;

namespace QFace.Sdk.RedisCache.Services.Providers;

/// <summary>Required for faithful round-trips: with default settings, private setters silently deserialize to default values.</summary>
internal static class RedisJsonSettings
{
    public static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = new PrivateSetterContractResolver(),
        ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
    };

    private sealed class PrivateSetterContractResolver : DefaultContractResolver
    {
        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            var property = base.CreateProperty(member, memberSerialization);
            if (!property.Writable && member is PropertyInfo propertyInfo)
            {
                property.Writable = propertyInfo.GetSetMethod(nonPublic: true) != null;
            }
            return property;
        }
    }
}
