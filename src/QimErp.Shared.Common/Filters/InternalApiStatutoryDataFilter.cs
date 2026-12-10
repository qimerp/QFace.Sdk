using Microsoft.Extensions.Options;
using QimErp.Shared.Common.Options;
using QimErp.Shared.Common.Services.Employees;

namespace QimErp.Shared.Common.Filters;

/// <summary>Must run after <see cref="InternalApiSignedTenantFilter"/>; it reads the tenant that filter verified.</summary>
public sealed class InternalApiStatutoryDataFilter(IOptions<InternalApiOptions> options, TimeProvider timeProvider) : IEndpointFilter
{
    public const string ItemKey = "QimErp.VerifiedStatutoryDataAccess";
    private const string AccessDenied = "Statutory data access denied.";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        http.Items.Remove(ItemKey);
        if (!IsRequested(http.Request))
            return await next(context);

        var key = options.Value.StatutoryDataKey;
        var tenant = http.GetVerifiedServiceTenant();
        var timestamps = http.Request.Headers[InternalServiceSignature.TimestampHeader];
        var signatures = http.Request.Headers[InternalServiceSignature.StatutorySignatureHeader];
        if (!InternalApiOptions.IsStrongStatutoryDataKey(key) || string.Equals(key, options.Value.ExpectedApiKey, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(tenant) || timestamps.Count != 1 || signatures.Count != 1
            || string.IsNullOrEmpty(timestamps[0]) || string.IsNullOrEmpty(signatures[0])
            || !InternalServiceSignature.VerifyStatutory(key, tenant, http.Request.Method,
                http.Request.Path.Value ?? string.Empty, timestamps[0]!, signatures[0]!,
                options.Value.SignedTenantValidity, timeProvider.GetUtcNow()))
            return Results.Problem(detail: AccessDenied, statusCode: StatusCodes.Status403Forbidden);

        http.Items[ItemKey] = true;
        return await next(context);
    }

    public static bool IsRequested(HttpRequest request) =>
        string.Equals(request.Query[EmployeeSyncProjectionClient.IncludeStatutoryQueryParameter], bool.TrueString,
            StringComparison.OrdinalIgnoreCase);
}

public static class VerifiedStatutoryDataAccessExtensions
{
    public static bool HasVerifiedStatutoryDataAccess(this HttpContext httpContext) =>
        httpContext.Items.TryGetValue(InternalApiStatutoryDataFilter.ItemKey, out var value) && value is true;
}
