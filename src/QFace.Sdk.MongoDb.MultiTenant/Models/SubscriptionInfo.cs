namespace QFace.Sdk.MongoDb.MultiTenant.Models;

public class AddressInfo
{
    public string Street { get; set; } = string.Empty;
        
    public string City { get; set; } = string.Empty;
        
    public string State { get; set; } = string.Empty;
        
    public string PostalCode { get; set; } = string.Empty;
        
    public string Country { get; set; } = string.Empty;
}

public class ContactInfo
{
    public string AdminName { get; set; } = string.Empty;
        
    public string AdminEmail { get; set; } = string.Empty;
        
    public string AdminPhone { get; set; } = string.Empty;
        
    public string CompanyName { get; set; } = string.Empty;
        
    public string CompanyWebsite { get; set; } = string.Empty;
        
    public AddressInfo Address { get; set; } = new();
}


public class SubscriptionInfo
{
    public string Tier { get; set; } = "Free";
        
    public DateTime? ExpiryDate { get; set; }
        
    public bool IsTrialAccount { get; set; }
        
    public int? MaxUsers { get; set; }
        
    public long? MaxStorageMB { get; set; }
        
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        
    public DateTime? LastRenewedDate { get; set; }
}