namespace QimErp.Shared.Common.Activities.Inventory;

public enum InventoryValuationDirection
{
    In = 1,
    Out = 2
}

/// <summary>Economic role of the non-inventory side of a valuation journal; Finance maps it to an account.</summary>
public enum InventoryValuationOffset
{
    GoodsReceivedNotInvoiced = 1,
    CostOfGoodsSold,
    InventoryAdjustment,
    DamageWriteOff,
    TransferClearing,
    Consumption,
    TransitLoss
}

/// <summary>Operations → Finance GL: one posted journal per stock movement, idempotent by <see cref="MovementId"/>.</summary>
public class InventoryValuationGlRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public List<string>? SelectedModules { get; set; }
    public Guid MovementId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public long WarehouseId { get; set; }
    public string MovementType { get; set; } = string.Empty;
    public InventoryValuationDirection Direction { get; set; }
    public InventoryValuationOffset OffsetRole { get; set; }

    /// <summary>Absolute quantity (≥ 0); direction is carried by <see cref="Direction"/>.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Value booked on the inventory account; ≥ 0, 2 dp.</summary>
    public decimal InventoryValue { get; set; }

    /// <summary>Value booked on the offset account; ≥ 0, 2 dp. The difference to <see cref="InventoryValue"/> posts to purchase price variance.</summary>
    public decimal OffsetValue { get; set; }

    public string CurrencyCode { get; set; } = string.Empty;

    /// <summary>Null or empty posts to the Inventory system account; a non-empty id that is not an active tenant Asset posting account fails the posting.</summary>
    public string? InventoryAccountId { get; set; }

    /// <summary>Only for CostOfGoodsSold, InventoryAdjustment, DamageWriteOff and Consumption (tenant Expense account); must be empty for other roles.</summary>
    public string? OffsetAccountId { get; set; }

    public Guid? PurchaseOrderLineId { get; set; }
    public string SourceDocType { get; set; } = string.Empty;
    public string SourceDocId { get; set; } = string.Empty;
    public string? SourceDocNumber { get; set; }
    public DateOnly PostingDate { get; set; }
    public bool CostEstimated { get; set; }
}
