using System.Net;
using System.Net.Http.Json;
using System.Globalization;
using QimErp.Shared.Common.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using QimErp.Shared.Common.Contracts;
using QimErp.Shared.Common.Options;
using QimErp.Shared.Common.Services.Auth;
using QimErp.Shared.Common.Sync;
using Temporalio.Exceptions;

namespace QimErp.Shared.Common.Services.Employees;

public sealed class EmployeeSyncProjectionClient(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IOptions<InternalApiOptions> internalApiOptions,
    ICurrentUserService currentUserService,
    ILogger<EmployeeSyncProjectionClient> logger,
    TimeProvider timeProvider) : IEmployeeSyncProjectionClient
{
    public const string HttpClientName = nameof(EmployeeSyncProjectionClient);

    /// <summary>SSNIT and TIN are filled only when this query parameter is "true"; only Payroll may send it.</summary>
    public const string IncludeStatutoryQueryParameter = "includeStatutory";
    internal const string IncludeStatutoryFlag = IncludeStatutoryQueryParameter + "=true";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public Task<EmployeeSyncProjection?> GetAsync(Guid employeeId, CancellationToken cancellationToken = default)
        => GetAsync(employeeId, includeStatutory: false, cancellationToken);

    public Task<EmployeeSyncProjection?> GetAsync(Guid employeeId, bool includeStatutory, CancellationToken cancellationToken = default)
        => GetProjectionAsync(employeeId, "sync-projection", includeStatutory, cancellationToken);

    public async Task<string?> GetDeletionEmailAsync(Guid employeeId, CancellationToken cancellationToken = default)
        => (await GetProjectionAsync(employeeId, "deletion-identity", includeStatutory: false, cancellationToken))?.Email;

    private async Task<EmployeeSyncProjection?> GetProjectionAsync(Guid employeeId, string resource, bool includeStatutory,
        CancellationToken cancellationToken)
    {
        var statutoryKey = internalApiOptions.Value.StatutoryDataKey;
        if (includeStatutory && !InternalApiOptions.IsStrongStatutoryDataKey(statutoryKey))
            throw new InvalidOperationException(
                $"{InternalApiOptions.StatutoryDataKeyConfigKey} is not configured or is shorter than {InternalApiOptions.MinimumStatutoryDataKeyBytes} bytes; SSNIT and TIN cannot be requested.");

        var baseUrl = configuration["People:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            logger.LogError("People:BaseUrl is not configured — cannot load employee sync projection {EmployeeId}", employeeId);
            return null;
        }

        var apiKey = internalApiOptions.Value.ExpectedApiKey;
        if (string.IsNullOrEmpty(apiKey))
        {
            logger.LogError("InternalApi:ExpectedApiKey is not configured — cannot call People sync projection");
            return null;
        }

        var tenantId = currentUserService.GetTenantId();
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            logger.LogError("TenantId is not set — cannot call People sync projection for {EmployeeId}", employeeId);
            return null;
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        var tenant = tenantId.Trim();
        var path = $"/internal/employees/{employeeId:D}/{resource}";
        var timestamp = timeProvider.GetUtcNow();
        var query = includeStatutory ? "?" + IncludeStatutoryFlag : string.Empty;
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), path.TrimStart('/') + query));
        request.Headers.Add("X-Internal-Api-Key", apiKey);
        request.Headers.Add(InternalServiceSignature.TenantHeader, tenant);
        request.Headers.Add(InternalServiceSignature.TimestampHeader, timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        request.Headers.Add(InternalServiceSignature.SignatureHeader,
            InternalServiceSignature.Sign(apiKey, tenant, request.Method.Method, path, timestamp));
        if (includeStatutory)
            request.Headers.Add(InternalServiceSignature.StatutorySignatureHeader,
                InternalServiceSignature.SignStatutory(statutoryKey, tenant, request.Method.Method, path, timestamp));
        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        if (includeStatutory && response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new ApplicationFailureException(
                $"People denied the statutory projection request; check that {InternalApiOptions.StatutoryDataKeyConfigKey} is configured identically on both services.",
                errorType: BulkSyncReasons.StatutoryAccessDenied,
                nonRetryable: true);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EmployeeSyncProjection>(JsonOptions, cancellationToken);
    }
}
