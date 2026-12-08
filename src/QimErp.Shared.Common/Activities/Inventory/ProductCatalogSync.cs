using Temporalio.Activities;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

public static class ProductCatalogSync
{
    public const string WorkflowType = "ProductCatalogSyncWorkflow";
    public const string WorkflowTaskQueue = "qimerp-operations-inventory-product-catalog-sync";
    public const string ActivityPrefix = "SyncProductCatalog:";
    public const string ActivityName = ActivityPrefix + "Finance";
    public const string ActivityTaskQueue = "qimerp-finance-ap-product-catalog-sync";
    public const int MaxBatchSize = 200;
    public const int MaxDescriptionLength = 1000;
    public const string ResyncWorkflowType = "ProductCatalogResyncWorkflow";

    public static string WorkflowId(string tenantId, Guid batchId) =>
        $"product-catalog-sync-{tenantId}-{batchId:N}";

    public static string ResyncWorkflowId(string tenantId, string? taskQueueSuffix) =>
        $"product-catalog-resync-{tenantId}{taskQueueSuffix}";

    public static string InstallResyncWorkflowId(string tenantId, string? taskQueueSuffix) =>
        $"product-catalog-resync-install-{tenantId}{taskQueueSuffix}";
}

/// <summary>Inventory → Finance snapshot of up to <see cref="ProductCatalogSync.MaxBatchSize"/> products; Finance drops a product snapshot older than the one it holds.</summary>
public class ProductCatalogSyncRequest
{
    public string TenantId { get; set; } = string.Empty;
    public Guid BatchId { get; set; }
    public List<string>? SelectedModules { get; set; }
    public List<ProductCatalogSnapshotData> Products { get; set; } = [];
}

public class ProductCatalogSnapshotData
{
    public Guid ProductId { get; set; }
    public string CompanyId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Sku { get; set; }
    public string? MeasurementCode { get; set; }
    public string? MeasurementName { get; set; }
    public string? CategoryName { get; set; }
    public bool IsForSale { get; set; }
    public bool IsForPurchase { get; set; }
    public decimal? SalesPrice { get; set; }
    public decimal? PurchasePrice { get; set; }
    public string? ImageUrl { get; set; }
    public string? Description { get; set; }
    public string? PurchaseTaxId { get; set; }
    public string? PurchaseTaxName { get; set; }
    public decimal? PurchaseTaxRate { get; set; }
    public bool IsActive { get; set; }

    /// <summary>The product was deleted in Inventory; Finance soft-deletes its row and keeps the version.</summary>
    public bool IsDeleted { get; set; }

    public long SourceVersion { get; set; }
}

/// <summary>Product ids only; the workflow reads the committed products when it runs.</summary>
public class ProductCatalogSyncWorkflowRequest
{
    public string TenantId { get; set; } = string.Empty;
    public Guid BatchId { get; set; }
    public List<Guid> ProductIds { get; set; } = [];
    public List<string>? SelectedModules { get; set; }
}

/// <summary>Started by Inventory on <see cref="ProductCatalogSync.WorkflowTaskQueue"/> when products are created, changed or removed.</summary>
[Workflow(ProductCatalogSync.WorkflowType)]
public interface IProductCatalogSyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(ProductCatalogSyncWorkflowRequest request);
}

/// <summary>Hosted by Finance on <see cref="ProductCatalogSync.ActivityTaskQueue"/>; idempotent per product by <see cref="ProductCatalogSnapshotData.SourceVersion"/>.</summary>
public interface IProductCatalogSyncActivity
{
    [Activity(ProductCatalogSync.ActivityName)]
    Task SyncAsync(ProductCatalogSyncRequest request);
}

public class ProductCatalogResyncRequest
{
    public string TenantId { get; set; } = string.Empty;
    public Guid? AfterId { get; set; }

    /// <summary>Copied onto every batch so the sync does not reload the tenant's modules; null reloads them per batch.</summary>
    public List<string>? SelectedModules { get; set; }
}

/// <summary>Hosted by Operations on <see cref="ProductCatalogSync.WorkflowTaskQueue"/>; started by Finance when Core Accounting is installed.</summary>
[Workflow(ProductCatalogSync.ResyncWorkflowType)]
public interface IProductCatalogResyncWorkflow
{
    [WorkflowRun]
    Task RunAsync(ProductCatalogResyncRequest request);
}
