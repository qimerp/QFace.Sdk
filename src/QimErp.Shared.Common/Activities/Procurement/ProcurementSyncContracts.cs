using Temporalio.Activities;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Procurement;

public static class PurchaseOrderCommittedSync
{
    public const string WorkflowType = "PurchaseOrderCommittedSyncWorkflow";
    public const string WorkflowTaskQueue = "qimerp-operations-procurement-po-sync";
    public const string ActivityName = "SyncPurchaseOrderCommitted:Finance";
    public const string ActivityTaskQueue = "qimerp-finance-ap-procurement-po-sync";

    public static string WorkflowId(string tenantId, Guid purchaseOrderId, int revision) =>
        $"procurement-po-committed-{tenantId}-{purchaseOrderId:N}-r{revision}";
}

public class PurchaseOrderCommittedSyncRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public List<string>? SelectedModules { get; set; }
    public PurchaseOrderCommittedData Order { get; set; } = new();
}

public class PurchaseOrderCommittedData
{
    public Guid PurchaseOrderId { get; set; }
    public int Revision { get; set; } = 1;
    public string Code { get; set; } = string.Empty;
    public string? ReferenceNo { get; set; }
    public DateOnly OrderDate { get; set; }
    public Guid VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string VendorCode { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = string.Empty;
    public Guid? PaymentTermId { get; set; }
    public string? PaymentTermName { get; set; }
    public decimal TolerancePercent { get; set; } = 5m;
    public Guid? DefaultWarehouseId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedByUserId { get; set; }
    public decimal NetAmount { get; set; }
    public List<PurchaseOrderCommittedLineData> Lines { get; set; } = [];
}

public class PurchaseOrderCommittedLineData
{
    // Preserved identically in Finance AP so ApGrni and 3-Way Match correlate without cross-module FKs.
    public Guid PurchaseOrderLineId { get; set; }
    public Guid? ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? Sku { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public string? Measurement { get; set; }
    public string? TaxName { get; set; }
    public decimal TaxRate { get; set; }
    public Guid? ExpenseAccountId { get; set; }
    public Guid? CostCenterId { get; set; }

    // True: a service sign-off completes the line. False: a goods receipt does. Null: the sender did not say.
    public bool? ConfirmedBySignOff { get; set; }
}

[Workflow(PurchaseOrderCommittedSync.WorkflowType)]
public interface IPurchaseOrderCommittedSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(PurchaseOrderCommittedSyncRequest request);
}

public interface IPurchaseOrderCommittedSyncActivity
{
    [Activity(PurchaseOrderCommittedSync.ActivityName)]
    Task SyncAsync(PurchaseOrderCommittedSyncRequest request);
}

public static class SupplierQualifiedSync
{
    public const string WorkflowType = "SupplierQualifiedSyncWorkflow";
    public const string WorkflowTaskQueue = "qimerp-operations-procurement-supplier-sync";
    public const string ActivityName = "SyncSupplierQualified:Finance";
    public const string ActivityTaskQueue = "qimerp-finance-ap-supplier-qualified-sync";

    public static string WorkflowId(string tenantId, Guid qualificationId) =>
        $"procurement-supplier-qualified-{tenantId}-{qualificationId:N}";
}

public class SupplierQualifiedSyncRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public List<string>? SelectedModules { get; set; }
    public SupplierQualificationData Supplier { get; set; } = new();
}

public class SupplierQualificationData
{
    public Guid QualificationId { get; set; }
    public string LegalName { get; set; } = string.Empty;
    public string? RegistrationNumber { get; set; }
    public string? TaxIdentificationNumber { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? CurrencyCode { get; set; }
}

[Workflow(SupplierQualifiedSync.WorkflowType)]
public interface ISupplierQualifiedSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(SupplierQualifiedSyncRequest request);
}

public interface ISupplierQualifiedSyncActivity
{
    [Activity(SupplierQualifiedSync.ActivityName)]
    Task<Guid> SyncAsync(SupplierQualifiedSyncRequest request);
}
