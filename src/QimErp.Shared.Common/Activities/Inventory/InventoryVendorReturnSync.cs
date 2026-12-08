using Temporalio.Activities;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

public static class InventoryVendorReturnSync
{
    public const string WorkflowType = "InventoryVendorReturnSyncWorkflow";
    public const string WorkflowTaskQueue = "qimerp-operations-inventory-vendor-return-sync";
    public const string ActivityName = "SyncInventoryVendorReturn:Finance";
    public const string ActivityTaskQueue = "qimerp-finance-ap-inventory-vendor-return-sync";

    public static string WorkflowId(string tenantId, Guid vendorReturnId) =>
        $"inventory-vendor-return-sync-{tenantId}-{vendorReturnId:N}";
}

/// <summary>Operations → Finance AP: a posted return to vendor, idempotent by <see cref="InventoryVendorReturnData.VendorReturnId"/>.</summary>
public class InventoryVendorReturnSyncRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public List<string>? SelectedModules { get; set; }
    public InventoryVendorReturnData Return { get; set; } = new();
}

public class InventoryVendorReturnData
{
    public Guid VendorReturnId { get; set; }
    public string Number { get; set; } = string.Empty;
    public string VendorId { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public DateOnly ReturnDate { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public bool ReplacementExpected { get; set; }
    public List<InventoryVendorReturnLineData> Lines { get; set; } = [];
}

public class InventoryVendorReturnLineData
{
    public Guid LineId { get; set; }
    public Guid? PurchaseOrderLineId { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;

    /// <summary>In the purchase-order unit when <see cref="PurchaseOrderLineId"/> is set, otherwise in the return line's unit.</summary>
    public decimal Quantity { get; set; }

    public string? MeasurementCode { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineValue { get; set; }
}

/// <summary>Started by Operations on <see cref="InventoryVendorReturnSync.WorkflowTaskQueue"/> after a return to vendor posts.</summary>
[Workflow(InventoryVendorReturnSync.WorkflowType)]
public interface IInventoryVendorReturnSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(InventoryVendorReturnSyncRequest request);
}

/// <summary>Hosted by Finance on <see cref="InventoryVendorReturnSync.ActivityTaskQueue"/>; idempotent by <see cref="InventoryVendorReturnData.VendorReturnId"/>.</summary>
public interface IInventoryVendorReturnSyncActivity
{
    [Activity(InventoryVendorReturnSync.ActivityName)]
    Task SyncAsync(InventoryVendorReturnSyncRequest request);
}
