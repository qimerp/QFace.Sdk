namespace QimErp.Shared.Common.Integrations.Paystack;

public enum PaystackOutcomeStatus
{
    Succeeded,
    InvalidInput,
    NotFound,
    RateLimited,
    UnsupportedCountry,
    NotConfigured,
    Unavailable
}

public sealed record PaystackResult<T>(
    PaystackOutcomeStatus Status,
    T? Data = default,
    string? ErrorCode = null,
    string? Message = null,
    int? RetryAfterSeconds = null)
{
    public bool IsSuccess => Status == PaystackOutcomeStatus.Succeeded && Data is not null;

    public bool ShouldFallbackToManual => Status is
        PaystackOutcomeStatus.Unavailable or
        PaystackOutcomeStatus.RateLimited or
        PaystackOutcomeStatus.UnsupportedCountry or
        PaystackOutcomeStatus.NotConfigured;

    public static PaystackResult<T> Ok(T data) => new(PaystackOutcomeStatus.Succeeded, data);

    public static PaystackResult<T> Fail(
        PaystackOutcomeStatus status,
        string? errorCode,
        string? message,
        int? retryAfterSeconds = null) =>
        new(status, default, errorCode, message, retryAfterSeconds);
}

public sealed record PaystackBankEntry(
    int Id,
    string Name,
    string Slug,
    string Code,
    string? LongCode,
    string? Gateway,
    bool PayWithBank,
    bool Active,
    string Country,
    string Currency,
    string Type);

public sealed record PaystackResolvedAccount(
    string AccountNumber,
    string AccountName,
    string BankCode,
    int? BankId = null);

public sealed record PaystackInitializeTransactionRequest(
    string Email,
    long AmountMinorUnits,
    string Currency,
    string Reference,
    string? CallbackUrl = null,
    string? SubaccountCode = null,
    IReadOnlyDictionary<string, object>? Metadata = null);

public sealed record PaystackInitializeTransactionResponse(
    string AuthorizationUrl,
    string AccessCode,
    string Reference);

public sealed record PaystackVerifiedTransaction(
    string Reference,
    string Status,
    long AmountMinorUnits,
    string Currency,
    DateTimeOffset? PaidAt,
    string? Channel,
    string? CustomerEmail,
    string? AuthorizationCode,
    string? CardType,
    string? Last4,
    string? Bank);

public sealed record PaystackMoMoChargeRequest(
    string Email,
    long AmountMinorUnits,
    string Currency,
    string Reference,
    string PhoneNumber,
    string ProviderCode,
    IReadOnlyDictionary<string, object>? Metadata = null);

public sealed record PaystackMoMoChargeResponse(
    string Reference,
    string Status,
    string? DisplayText,
    string? GatewayResponse);

public sealed record PaystackTransferRecipientRequest(
    string Type,
    string Name,
    string AccountNumber,
    string BankCode,
    string Currency);

public sealed record PaystackTransferRecipientResponse(
    string RecipientCode,
    string Name,
    string Type,
    string Currency);

public sealed record PaystackTransferRequest(
    long AmountMinorUnits,
    string RecipientCode,
    string Reference,
    string Reason,
    string Currency);

public sealed record PaystackTransferItemRequest(
    long AmountMinorUnits,
    string RecipientCode,
    string Reference,
    string Reason);

public sealed record PaystackBulkTransferRequest(
    string Currency,
    IReadOnlyList<PaystackTransferItemRequest> Transfers);

public sealed record PaystackTransferResponse(
    string TransferCode,
    string Reference,
    string Status,
    long AmountMinorUnits,
    string Currency);

public sealed record PaystackCustomerRequest(
    string Email,
    string FirstName,
    string LastName,
    string? Phone = null);

public sealed record PaystackCustomerResponse(
    string CustomerCode,
    string Email);

public sealed record PaystackDedicatedAccountRequest(
    string CustomerCode,
    string? PreferredBank = null,
    string? Country = null);

public sealed record PaystackDedicatedAccountResponse(
    string AccountNumber,
    string AccountName,
    string BankName,
    string BankSlug,
    string Currency,
    bool Active);

public static class PaystackCountryRules
{
    public sealed record CountryProfile(
        string Iso2,
        string PaystackCountry,
        string Currency,
        string BankType,
        string? MobileMoneyType,
        bool SupportsBankResolve);

    private static readonly IReadOnlyDictionary<string, CountryProfile> Profiles =
        new Dictionary<string, CountryProfile>(StringComparer.OrdinalIgnoreCase)
        {
            ["GH"] = new("GH", "ghana", "GHS", "ghipss", "mobile_money", true),
            ["NG"] = new("NG", "nigeria", "NGN", "nuban", null, true),
            ["KE"] = new("KE", "kenya", "KES", "kepss", "mobile_money", true),
            ["ZA"] = new("ZA", "south africa", "ZAR", "basa", null, false),
        };

    public static bool TryGetProfile(string? countryCode, out CountryProfile profile)
    {
        if (string.IsNullOrWhiteSpace(countryCode))
        {
            profile = Profiles["GH"];
            return true;
        }
        return Profiles.TryGetValue(countryCode.Trim().ToUpperInvariant(), out profile!);
    }

    private static readonly CountryProfile[] AllProfiles = Profiles.Values.ToArray();

    public static IReadOnlyCollection<CountryProfile> All => AllProfiles;

    public static string? NormalizeMobileMoneyBankCode(string? providerOrCode)
    {
        if (string.IsNullOrWhiteSpace(providerOrCode)) return null;
        return providerOrCode.Trim().ToUpperInvariant() switch
        {
            "MTN" or "MTN-MOMO" or "MTN MOMO" or "MTN MOBILE MONEY" => "MTN",
            "VOD" or "TELECEL" or "TELECEL-CASH" or "TELECEL CASH" or "VODAFONE" or "VODAFONE CASH" => "VOD",
            "ATL" or "AT" or "AT-MONEY" or "AT MONEY" or "AIRTELTIGO" or "AIRTELTIGO MONEY" => "ATL",
            "MPESA" or "M-PESA" => "MPESA",
            var code when code.Length is >= 2 and <= 12 && code.All(char.IsLetterOrDigit) => code,
            _ => null
        };
    }

    public static string NormalizeAccountNumber(string? accountNumber) =>
        string.IsNullOrWhiteSpace(accountNumber)
            ? string.Empty
            : new string(accountNumber.Where(char.IsDigit).ToArray());
}
