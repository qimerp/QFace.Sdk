using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace QimErp.Shared.Common.Integrations.Paystack;

public sealed class PaystackClient(
    HttpClient httpClient,
    ILogger<PaystackClient> logger) : IPaystackClient
{
    public const string HttpClientName = "PaystackClient";
    private const int MaxBulkBatchSize = 100;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<PaystackResult<IReadOnlyList<PaystackBankEntry>>> ListBanksAsync(
        string secretKey,
        string countryCode,
        string? channelType = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<IReadOnlyList<PaystackBankEntry>>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        if (!PaystackCountryRules.TryGetProfile(countryCode, out var profile))
            return PaystackResult<IReadOnlyList<PaystackBankEntry>>.Fail(
                PaystackOutcomeStatus.UnsupportedCountry, "Paystack.UnsupportedCountry", $"Country {countryCode} is not supported by Paystack.");

        var query = new StringBuilder($"bank?country={Uri.EscapeDataString(profile.PaystackCountry)}&perPage=200");
        if (!string.IsNullOrWhiteSpace(channelType))
            query.Append("&type=").Append(Uri.EscapeDataString(channelType.Trim().ToLowerInvariant()));

        var result = await SendAsync<List<BankRaw>>(HttpMethod.Get, query.ToString(), secretKey, null, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
            return PaystackResult<IReadOnlyList<PaystackBankEntry>>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        var banks = result.Data
            .Where(b => !string.IsNullOrWhiteSpace(b.Code) && !string.IsNullOrWhiteSpace(b.Name))
            .Select(b => new PaystackBankEntry(
                b.Id,
                b.Name!.Trim(),
                b.Slug?.Trim() ?? string.Empty,
                b.Code!.Trim(),
                b.Longcode?.Trim(),
                b.Gateway?.Trim(),
                b.PayWithBank,
                b.Active,
                b.Country?.Trim() ?? profile.PaystackCountry,
                b.Currency?.Trim() ?? profile.Currency,
                b.Type?.Trim() ?? channelType ?? profile.BankType))
            .ToArray();

        return PaystackResult<IReadOnlyList<PaystackBankEntry>>.Ok(banks);
    }

    public async Task<PaystackResult<PaystackResolvedAccount>> ResolveAccountAsync(
        string secretKey,
        string accountNumber,
        string bankCode,
        string countryCode = "GH",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackResolvedAccount>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        if (!PaystackCountryRules.TryGetProfile(countryCode, out var profile) || !profile.SupportsBankResolve)
            return PaystackResult<PaystackResolvedAccount>.Fail(
                PaystackOutcomeStatus.UnsupportedCountry, "Paystack.UnsupportedCountry", "Automatic account resolution is not supported for this country.");

        var normalized = PaystackCountryRules.NormalizeAccountNumber(accountNumber);
        var cleanCode = bankCode?.Trim() ?? string.Empty;
        if (normalized.Length < 6 || normalized.Length > 20 || string.IsNullOrWhiteSpace(cleanCode))
            return PaystackResult<PaystackResolvedAccount>.Fail(
                PaystackOutcomeStatus.InvalidInput, "Paystack.InvalidAccount", "Provide a valid account number and bank code.");

        var path = $"bank/resolve?account_number={Uri.EscapeDataString(normalized)}&bank_code={Uri.EscapeDataString(cleanCode)}";
        var result = await SendAsync<ResolveRaw>(HttpMethod.Get, path, secretKey, null, cancellationToken);
        if (!result.IsSuccess || result.Data is null || string.IsNullOrWhiteSpace(result.Data.AccountName))
        {
            logger.LogInformation(
                "Paystack account resolve outcome={Status} bankCode={BankCode} account={MaskedAccount}",
                result.Status, cleanCode, PaystackWebhookVerifier.MaskAccount(normalized));
            return PaystackResult<PaystackResolvedAccount>.Fail(
                result.IsSuccess ? PaystackOutcomeStatus.NotFound : result.Status,
                result.ErrorCode ?? "Paystack.ResolveFailed",
                result.Message ?? "Account details could not be resolved.",
                result.RetryAfterSeconds);
        }

        return PaystackResult<PaystackResolvedAccount>.Ok(new PaystackResolvedAccount(
            result.Data.AccountNumber?.Trim() ?? normalized,
            result.Data.AccountName.Trim(),
            cleanCode,
            result.Data.BankId));
    }

    public async Task<PaystackResult<PaystackInitializeTransactionResponse>> InitializeTransactionAsync(
        string secretKey,
        PaystackInitializeTransactionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackInitializeTransactionResponse>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var payload = new Dictionary<string, object?>
        {
            ["email"] = request.Email,
            ["amount"] = request.AmountMinorUnits.ToString(),
            ["currency"] = request.Currency.Trim().ToUpperInvariant(),
            ["reference"] = request.Reference,
            ["callback_url"] = request.CallbackUrl,
            ["subaccount"] = request.SubaccountCode,
            ["metadata"] = request.Metadata
        };

        var result = await SendAsync<InitializeRaw>(HttpMethod.Post, "transaction/initialize", secretKey, payload, cancellationToken);
        if (!result.IsSuccess || result.Data is null || string.IsNullOrWhiteSpace(result.Data.AuthorizationUrl))
            return PaystackResult<PaystackInitializeTransactionResponse>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackInitializeTransactionResponse>.Ok(new PaystackInitializeTransactionResponse(
            result.Data.AuthorizationUrl,
            result.Data.AccessCode ?? string.Empty,
            result.Data.Reference ?? request.Reference));
    }

    public async Task<PaystackResult<PaystackVerifiedTransaction>> VerifyTransactionAsync(
        string secretKey,
        string reference,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackVerifiedTransaction>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var result = await SendAsync<VerifyTransactionRaw>(
            HttpMethod.Get, $"transaction/verify/{Uri.EscapeDataString(reference.Trim())}", secretKey, null, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
            return PaystackResult<PaystackVerifiedTransaction>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackVerifiedTransaction>.Ok(new PaystackVerifiedTransaction(
            result.Data.Reference ?? reference,
            result.Data.Status ?? string.Empty,
            result.Data.Amount,
            result.Data.Currency ?? string.Empty,
            result.Data.PaidAt,
            result.Data.Channel,
            result.Data.Customer?.Email,
            result.Data.Authorization?.AuthorizationCode,
            result.Data.Authorization?.CardType,
            result.Data.Authorization?.Last4,
            result.Data.Authorization?.Bank));
    }

    public async Task<PaystackResult<PaystackMoMoChargeResponse>> ChargeMobileMoneyAsync(
        string secretKey,
        PaystackMoMoChargeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackMoMoChargeResponse>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var provider = PaystackCountryRules.NormalizeMobileMoneyBankCode(request.ProviderCode)?.ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(provider))
            return PaystackResult<PaystackMoMoChargeResponse>.Fail(
                PaystackOutcomeStatus.InvalidInput, "Paystack.InvalidProvider", "Unsupported mobile money provider.");

        var payload = new Dictionary<string, object?>
        {
            ["email"] = request.Email,
            ["amount"] = request.AmountMinorUnits.ToString(),
            ["currency"] = request.Currency.Trim().ToUpperInvariant(),
            ["reference"] = request.Reference,
            ["mobile_money"] = new { phone = PaystackCountryRules.NormalizeAccountNumber(request.PhoneNumber), provider },
            ["metadata"] = request.Metadata
        };

        var result = await SendAsync<MoMoChargeRaw>(HttpMethod.Post, "charge", secretKey, payload, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
            return PaystackResult<PaystackMoMoChargeResponse>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackMoMoChargeResponse>.Ok(new PaystackMoMoChargeResponse(
            result.Data.Reference ?? request.Reference,
            result.Data.Status ?? "pending",
            result.Data.DisplayText,
            result.Data.GatewayResponse));
    }

    public async Task<PaystackResult<PaystackTransferRecipientResponse>> CreateRecipientAsync(
        string secretKey,
        PaystackTransferRecipientRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackTransferRecipientResponse>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var payload = new
        {
            type = request.Type.Trim().ToLowerInvariant(),
            name = request.Name.Trim(),
            account_number = PaystackCountryRules.NormalizeAccountNumber(request.AccountNumber),
            bank_code = request.BankCode.Trim(),
            currency = request.Currency.Trim().ToUpperInvariant()
        };

        var result = await SendAsync<RecipientRaw>(HttpMethod.Post, "transferrecipient", secretKey, payload, cancellationToken);
        if (!result.IsSuccess || result.Data is null || string.IsNullOrWhiteSpace(result.Data.RecipientCode))
            return PaystackResult<PaystackTransferRecipientResponse>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackTransferRecipientResponse>.Ok(new PaystackTransferRecipientResponse(
            result.Data.RecipientCode,
            result.Data.Name ?? request.Name,
            result.Data.Type ?? request.Type,
            result.Data.Currency ?? request.Currency));
    }

    public async Task<PaystackResult<PaystackTransferResponse>> InitiateTransferAsync(
        string secretKey,
        PaystackTransferRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackTransferResponse>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var payload = new
        {
            source = "balance",
            amount = request.AmountMinorUnits,
            recipient = request.RecipientCode,
            reference = request.Reference,
            reason = request.Reason,
            currency = request.Currency.Trim().ToUpperInvariant()
        };

        var result = await SendAsync<TransferRaw>(HttpMethod.Post, "transfer", secretKey, payload, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
            return PaystackResult<PaystackTransferResponse>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackTransferResponse>.Ok(new PaystackTransferResponse(
            result.Data.TransferCode ?? string.Empty,
            result.Data.Reference ?? request.Reference,
            result.Data.Status ?? "pending",
            result.Data.Amount,
            result.Data.Currency ?? request.Currency));
    }

    public async Task<PaystackResult<IReadOnlyList<PaystackTransferResponse>>> InitiateBulkTransferAsync(
        string secretKey,
        PaystackBulkTransferRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<IReadOnlyList<PaystackTransferResponse>>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        if (request.Transfers.Count == 0 || request.Transfers.Count > MaxBulkBatchSize)
            return PaystackResult<IReadOnlyList<PaystackTransferResponse>>.Fail(
                PaystackOutcomeStatus.InvalidInput, "Paystack.InvalidBatchSize", $"Bulk transfer batch must contain 1 to {MaxBulkBatchSize} items.");

        var payload = new
        {
            source = "balance",
            currency = request.Currency.Trim().ToUpperInvariant(),
            transfers = request.Transfers.Select(t => new
            {
                amount = t.AmountMinorUnits,
                recipient = t.RecipientCode,
                reference = t.Reference,
                reason = t.Reason
            }).ToArray()
        };

        var result = await SendAsync<List<TransferRaw>>(HttpMethod.Post, "transfer/bulk", secretKey, payload, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
            return PaystackResult<IReadOnlyList<PaystackTransferResponse>>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        var items = result.Data.Select(t => new PaystackTransferResponse(
            t.TransferCode ?? string.Empty,
            t.Reference ?? string.Empty,
            t.Status ?? "pending",
            t.Amount,
            t.Currency ?? request.Currency)).ToArray();

        return PaystackResult<IReadOnlyList<PaystackTransferResponse>>.Ok(items);
    }

    public async Task<PaystackResult<PaystackTransferResponse>> VerifyTransferAsync(
        string secretKey,
        string reference,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackTransferResponse>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var result = await SendAsync<TransferRaw>(
            HttpMethod.Get, $"transfer/verify/{Uri.EscapeDataString(reference.Trim())}", secretKey, null, cancellationToken);
        if (!result.IsSuccess || result.Data is null)
            return PaystackResult<PaystackTransferResponse>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackTransferResponse>.Ok(new PaystackTransferResponse(
            result.Data.TransferCode ?? string.Empty,
            result.Data.Reference ?? reference,
            result.Data.Status ?? string.Empty,
            result.Data.Amount,
            result.Data.Currency ?? string.Empty));
    }

    public async Task<PaystackResult<PaystackCustomerResponse>> CreateCustomerAsync(
        string secretKey,
        PaystackCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackCustomerResponse>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var payload = new
        {
            email = request.Email.Trim(),
            first_name = request.FirstName.Trim(),
            last_name = request.LastName.Trim(),
            phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim()
        };

        var result = await SendAsync<CustomerRaw>(HttpMethod.Post, "customer", secretKey, payload, cancellationToken);
        if (!result.IsSuccess || result.Data is null || string.IsNullOrWhiteSpace(result.Data.CustomerCode))
            return PaystackResult<PaystackCustomerResponse>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackCustomerResponse>.Ok(new PaystackCustomerResponse(
            result.Data.CustomerCode,
            result.Data.Email ?? request.Email));
    }

    public async Task<PaystackResult<PaystackDedicatedAccountResponse>> CreateDedicatedAccountAsync(
        string secretKey,
        PaystackDedicatedAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            return PaystackResult<PaystackDedicatedAccountResponse>.Fail(
                PaystackOutcomeStatus.NotConfigured, "Paystack.NotConfigured", "Paystack is not configured.");

        var payload = new Dictionary<string, object?>
        {
            ["customer"] = request.CustomerCode.Trim(),
            ["preferred_bank"] = string.IsNullOrWhiteSpace(request.PreferredBank) ? null : request.PreferredBank.Trim(),
            ["country"] = string.IsNullOrWhiteSpace(request.Country) ? null : request.Country.Trim().ToUpperInvariant()
        };

        var result = await SendAsync<DedicatedAccountRaw>(HttpMethod.Post, "dedicated_account", secretKey, payload, cancellationToken);
        if (!result.IsSuccess || result.Data is null || string.IsNullOrWhiteSpace(result.Data.AccountNumber))
            return PaystackResult<PaystackDedicatedAccountResponse>.Fail(
                result.Status, result.ErrorCode, result.Message, result.RetryAfterSeconds);

        return PaystackResult<PaystackDedicatedAccountResponse>.Ok(new PaystackDedicatedAccountResponse(
            result.Data.AccountNumber,
            result.Data.AccountName ?? string.Empty,
            result.Data.Bank?.Name ?? string.Empty,
            result.Data.Bank?.Slug ?? string.Empty,
            result.Data.Currency ?? string.Empty,
            result.Data.Active));
    }

    private async Task<PaystackResult<T>> SendAsync<T>(
        HttpMethod method,
        string relativePath,
        string secretKey,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, relativePath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonOptions);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retryAfter = response.Headers.RetryAfter?.Delta is { } delta
                    ? Math.Max(1, (int)Math.Ceiling(delta.TotalSeconds))
                    : 60;
                return PaystackResult<T>.Fail(
                    PaystackOutcomeStatus.RateLimited, "Paystack.RateLimited",
                    "Paystack verification is temporarily rate-limited.", retryAfter);
            }

            PaystackEnvelope<T>? envelope = null;
            try
            {
                envelope = await response.Content.ReadFromJsonAsync<PaystackEnvelope<T>>(JsonOptions, cancellationToken);
            }
            catch (JsonException)
            {
                envelope = null;
            }

            if (response.IsSuccessStatusCode && envelope is { Status: true, Data: not null })
                return PaystackResult<T>.Ok(envelope.Data);

            var status = response.StatusCode switch
            {
                HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => PaystackOutcomeStatus.InvalidInput,
                HttpStatusCode.NotFound => PaystackOutcomeStatus.NotFound,
                _ => PaystackOutcomeStatus.Unavailable
            };

            return PaystackResult<T>.Fail(
                status,
                $"Paystack.Http{(int)response.StatusCode}",
                envelope?.Message ?? "Paystack request did not succeed.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Paystack API request failed ({ExceptionType}) for {Path}", ex.GetType().Name, relativePath.Split('?')[0]);
            return PaystackResult<T>.Fail(
                PaystackOutcomeStatus.Unavailable, "Paystack.Unavailable", "Paystack is temporarily unavailable.");
        }
    }

    private sealed record PaystackEnvelope<T>(bool Status, string? Message, T? Data);

    private sealed record BankRaw(
        int Id,
        string? Name,
        string? Slug,
        string? Code,
        string? Longcode,
        string? Gateway,
        [property: JsonPropertyName("pay_with_bank")] bool PayWithBank,
        bool Active,
        string? Country,
        string? Currency,
        string? Type);

    private sealed record ResolveRaw(
        [property: JsonPropertyName("account_number")] string? AccountNumber,
        [property: JsonPropertyName("account_name")] string? AccountName,
        [property: JsonPropertyName("bank_id")] int? BankId);

    private sealed record InitializeRaw(
        [property: JsonPropertyName("authorization_url")] string? AuthorizationUrl,
        [property: JsonPropertyName("access_code")] string? AccessCode,
        string? Reference);

    private sealed record VerifyTransactionRaw(
        string? Reference,
        string? Status,
        long Amount,
        string? Currency,
        [property: JsonPropertyName("paid_at")] DateTimeOffset? PaidAt,
        string? Channel,
        CustomerEmailRaw? Customer,
        AuthorizationRaw? Authorization);

    private sealed record CustomerEmailRaw(string? Email);

    private sealed record AuthorizationRaw(
        [property: JsonPropertyName("authorization_code")] string? AuthorizationCode,
        [property: JsonPropertyName("card_type")] string? CardType,
        string? Last4,
        string? Bank);

    private sealed record MoMoChargeRaw(
        string? Reference,
        string? Status,
        [property: JsonPropertyName("display_text")] string? DisplayText,
        [property: JsonPropertyName("gateway_response")] string? GatewayResponse);

    private sealed record RecipientRaw(
        [property: JsonPropertyName("recipient_code")] string? RecipientCode,
        string? Name,
        string? Type,
        string? Currency);

    private sealed record TransferRaw(
        [property: JsonPropertyName("transfer_code")] string? TransferCode,
        string? Reference,
        string? Status,
        long Amount,
        string? Currency);

    private sealed record CustomerRaw(
        [property: JsonPropertyName("customer_code")] string? CustomerCode,
        string? Email);

    private sealed record DedicatedAccountRaw(
        [property: JsonPropertyName("account_number")] string? AccountNumber,
        [property: JsonPropertyName("account_name")] string? AccountName,
        DedicatedBankRaw? Bank,
        string? Currency,
        bool Active);

    private sealed record DedicatedBankRaw(string? Name, string? Slug);
}
