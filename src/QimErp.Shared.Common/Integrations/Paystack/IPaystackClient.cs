namespace QimErp.Shared.Common.Integrations.Paystack;

public interface IPaystackDirectoryClient
{
    Task<PaystackResult<IReadOnlyList<PaystackBankEntry>>> ListBanksAsync(
        string secretKey,
        string countryCode,
        string? channelType = null,
        CancellationToken cancellationToken = default);
}

public interface IPaystackVerificationClient
{
    Task<PaystackResult<PaystackResolvedAccount>> ResolveAccountAsync(
        string secretKey,
        string accountNumber,
        string bankCode,
        string countryCode = "GH",
        CancellationToken cancellationToken = default);
}

public interface IPaystackCheckoutClient
{
    Task<PaystackResult<PaystackInitializeTransactionResponse>> InitializeTransactionAsync(
        string secretKey,
        PaystackInitializeTransactionRequest request,
        CancellationToken cancellationToken = default);

    Task<PaystackResult<PaystackVerifiedTransaction>> VerifyTransactionAsync(
        string secretKey,
        string reference,
        CancellationToken cancellationToken = default);

    Task<PaystackResult<PaystackMoMoChargeResponse>> ChargeMobileMoneyAsync(
        string secretKey,
        PaystackMoMoChargeRequest request,
        CancellationToken cancellationToken = default);
}

public interface IPaystackTransferClient
{
    Task<PaystackResult<PaystackTransferRecipientResponse>> CreateRecipientAsync(
        string secretKey,
        PaystackTransferRecipientRequest request,
        CancellationToken cancellationToken = default);

    Task<PaystackResult<PaystackTransferResponse>> InitiateTransferAsync(
        string secretKey,
        PaystackTransferRequest request,
        CancellationToken cancellationToken = default);

    Task<PaystackResult<IReadOnlyList<PaystackTransferResponse>>> InitiateBulkTransferAsync(
        string secretKey,
        PaystackBulkTransferRequest request,
        CancellationToken cancellationToken = default);

    Task<PaystackResult<PaystackTransferResponse>> VerifyTransferAsync(
        string secretKey,
        string reference,
        CancellationToken cancellationToken = default);
}

public interface IPaystackVirtualAccountClient
{
    Task<PaystackResult<PaystackCustomerResponse>> CreateCustomerAsync(
        string secretKey,
        PaystackCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<PaystackResult<PaystackDedicatedAccountResponse>> CreateDedicatedAccountAsync(
        string secretKey,
        PaystackDedicatedAccountRequest request,
        CancellationToken cancellationToken = default);
}

public interface IPaystackClient :
    IPaystackDirectoryClient,
    IPaystackVerificationClient,
    IPaystackCheckoutClient,
    IPaystackTransferClient,
    IPaystackVirtualAccountClient;
