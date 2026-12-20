namespace QimErp.Shared.Common.Entities.ValueObjects;

/// <summary>Exactly one provider per tenant is IsDefault; names are normalised to lowercase.</summary>
public class TenantAuthProvider
{
    public string Name { get; set; } = string.Empty;

    public bool IsDefault { get; set; }

    public Dictionary<string, string>? Config { get; set; }

    public TenantAuthProvider() { }

    public TenantAuthProvider(string name, bool isDefault = false)
    {
        Name = (name ?? string.Empty).Trim().ToLowerInvariant();
        IsDefault = isDefault;
    }

    public static TenantAuthProvider Credentials(bool isDefault = true) =>
        new(TenantAuthProviderNames.Credentials, isDefault);

    public static TenantAuthProvider Microsoft(bool isDefault = false) =>
        new(TenantAuthProviderNames.Microsoft, isDefault);

    public static TenantAuthProvider Google(bool isDefault = false) =>
        new(TenantAuthProviderNames.Google, isDefault);
}

public static class TenantAuthProviderNames
{
    public const string Credentials = "credentials";
    public const string Google = "google";
    public const string Microsoft = "microsoft";
}
