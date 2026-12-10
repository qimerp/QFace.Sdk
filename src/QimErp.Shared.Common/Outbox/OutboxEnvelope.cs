namespace QimErp.Shared.Common.Outbox;

/// <summary>Redelivery seeds tenant and company context from these fields before dispatch, keeping the original company isolation.</summary>
public sealed record OutboxEnvelope(string TenantId, string Data, string CompanyId = "")
{
    public static string Wrap(object message, string tenantId, string? companyId = null)
    {
        var data = JsonSerializer.Serialize(message, message.GetType());
        return JsonSerializer.Serialize(new OutboxEnvelope(tenantId ?? string.Empty, data, companyId ?? string.Empty));
    }

    public static OutboxEnvelope? Unwrap(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
            return null;

        return JsonSerializer.Deserialize<OutboxEnvelope>(payload);
    }
}
