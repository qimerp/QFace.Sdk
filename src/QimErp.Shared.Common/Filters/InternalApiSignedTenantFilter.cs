using Microsoft.Extensions.Options;
using QimErp.Shared.Common.Options;

namespace QimErp.Shared.Common.Filters;

/// <summary>
/// Companion to <see cref="InternalApiAuthFilter"/> for internal routes that act on a tenant.
/// Attach after it; endpoints read the tenant with <see cref="GetVerifiedServiceTenant"/>, never from the query
/// when it is non-null. Requests with signed headers that fail verification are always rejected.
/// </summary>
public class InternalApiSignedTenantFilter(IOptions<InternalApiOptions> options, TimeProvider? timeProvider = null) : IEndpointFilter
{
    public const string ItemKey = "QimErp.VerifiedServiceTenant";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var http = context.HttpContext;
        var headers = http.Request.Headers;
        var tenant = headers[InternalServiceSignature.TenantHeader].FirstOrDefault();
        var timestamp = headers[InternalServiceSignature.TimestampHeader].FirstOrDefault();
        var signature = headers[InternalServiceSignature.SignatureHeader].FirstOrDefault();
        var anySigned = tenant is not null || timestamp is not null || signature is not null;

        http.Items.Remove(ItemKey);

        if (!anySigned)
        {
            return options.Value.AllowLegacyTenantQuery
                ? await next(context)
                : Results.Unauthorized();
        }

        var opts = options.Value;
        if (string.IsNullOrEmpty(opts.ExpectedApiKey)
            || string.IsNullOrWhiteSpace(tenant)
            || string.IsNullOrEmpty(timestamp)
            || string.IsNullOrEmpty(signature)
            || !InternalServiceSignature.Verify(
                opts.ExpectedApiKey,
                tenant.Trim(),
                http.Request.Method,
                http.Request.Path.Value ?? string.Empty,
                timestamp,
                signature,
                opts.SignedTenantValidity,
                (timeProvider ?? TimeProvider.System).GetUtcNow()))
            return Results.Unauthorized();

        http.Items[ItemKey] = tenant.Trim();
        return await next(context);
    }
}

public static class VerifiedServiceTenantExtensions
{
    public static string? GetVerifiedServiceTenant(this HttpContext httpContext) =>
        httpContext.Items.TryGetValue(InternalApiSignedTenantFilter.ItemKey, out var value) ? value as string : null;
}
