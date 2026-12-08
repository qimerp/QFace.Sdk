namespace QimErp.Shared.Common.Activities.Inventory;

public class StockOnOrderSyncRequest
{
    public string TenantId { get; set; } = string.Empty;
    public PurchaseOrderOnOrderData OnOrder { get; set; } = null!;
}

public class PurchaseOrderOnOrderData
{
    public Guid PurchaseOrderId { get; set; }
    public string PurchaseOrderCode { get; set; } = string.Empty;
    public string VendorId { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public long? WarehouseId { get; set; }
    public List<PurchaseOrderOnOrderLineData> Lines { get; set; } = [];

    /// <summary>Payloads without an action are <see cref="PurchaseOrderOnOrderAction.Opened"/>.</summary>
    public PurchaseOrderOnOrderAction Action { get; set; } = PurchaseOrderOnOrderAction.Opened;
}

public enum PurchaseOrderOnOrderAction
{
    Opened = 0,
    Released = 1
}

public class PurchaseOrderOnOrderLineData
{
    public Guid LineId { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public Guid? PurchaseOrderLineId { get; set; }
    /// <summary>Null when the sender did not sync a price; never read it as zero cost.</summary>
    public decimal? UnitPrice { get; set; }
    public string? MeasurementCode { get; set; }
}
