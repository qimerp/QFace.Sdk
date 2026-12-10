namespace QFace.Sdk.MongoDb.MultiTenant.Models;

public class TenantBaseDocument:BaseDocument
{
    /// <summary>Empty when multi-tenancy is not in use.</summary>
    public string TenantId { get; set; }
}