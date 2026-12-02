namespace QimErp.Shared.Common.Activities.Inventory;

public static class PosSaleActivityTemporal
{
    public const string Workflow = "RecordCompletedPosSale";
    public const string Queue = "qimerp-finance-ar-pos-sale";
    public const string Paid = "Paid";
}

public sealed record PosSaleActivityRequest(
    Guid TenantId, Guid CompanyId, Guid SaleId, Guid CustomerId, long SourceVersion, Guid PayloadId);

/// <summary>Stored only in the protected lane; never pass this type to Temporal.</summary>
public sealed record PosSaleActivityPayload(
    string SaleCode, DateTimeOffset SoldAtUtc, string Currency, decimal TotalAmount, decimal PaidAmount,
    string PaymentStatus);

public static class PosRefundActivityTemporal
{
    public const string Workflow = "RecordCompletedPosRefund";
    public const string Queue = PosSaleActivityTemporal.Queue;
}

public sealed record PosRefundActivityRequest(
    Guid TenantId, Guid CompanyId, Guid SaleId, Guid CustomerId, Guid RefundId, long SourceVersion, Guid PayloadId);

/// <summary>Stored only in the protected lane; never pass this type to Temporal.</summary>
public sealed record PosRefundActivityPayload(
    string RefundCode, DateTimeOffset RefundedAtUtc, string Currency, decimal RefundedAmount);
