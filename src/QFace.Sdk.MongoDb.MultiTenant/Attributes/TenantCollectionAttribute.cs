namespace QFace.Sdk.MongoDb.MultiTenant.Attributes
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public class TenantCollectionAttribute : Attribute
    {
        public string? CollectionName { get; }

        public TenantCollectionAttribute()
        {
        }

        public TenantCollectionAttribute(string collectionName)
        {
            CollectionName = collectionName;
        }
    }
}