using Temporalio.Activities;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

public static class InventoryLandedCostGlPosting
{
    public const string WorkflowType = "InventoryLandedCostGlWorkflow";
    public const string WorkflowTaskQueue = "qimerp-operations-inventory-landed-cost-gl";
    public const string ActivityName = "PostInventoryLandedCostGl:Finance";
    public const string ActivityTaskQueue = "qimerp-finance-gl-inventory-landed-cost";

    public static string WorkflowId(string tenantId, Guid landedCostId) =>
        $"inventory-landed-cost-gl-{tenantId}-{landedCostId:N}";
}

/// <param name="InventoryAccountId">Null or empty posts to the Inventory system account.</param>
public record InventoryLandedCostGlLine(string? InventoryAccountId, decimal Capitalised, decimal Expensed, decimal Variance);

/// <summary>
/// Operations → Finance GL: one journal per posted landed cost document, idempotent by <see cref="LandedCostId"/>.
/// Every amount has at most 2 dp, and Σ Lines (Capitalised + Expensed + Variance) must equal <see cref="TotalCharges"/> exactly; otherwise Finance records the failure and does not retry.
/// </summary>
public class InventoryLandedCostGlRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public List<string>? SelectedModules { get; set; }
    public Guid LandedCostId { get; set; }
    public string Number { get; set; } = string.Empty;
    public DateOnly PostingDate { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public List<InventoryLandedCostGlLine> Lines { get; set; } = [];
    public decimal TotalCharges { get; set; }
}

/// <summary>Started by Operations on <see cref="InventoryLandedCostGlPosting.WorkflowTaskQueue"/>.</summary>
[Workflow(InventoryLandedCostGlPosting.WorkflowType)]
public interface IInventoryLandedCostGlWorkflow
{
    [WorkflowRun]
    Task RunAsync(InventoryLandedCostGlRequest request);
}

/// <summary>Hosted by Finance on <see cref="InventoryLandedCostGlPosting.ActivityTaskQueue"/>; idempotent by <see cref="InventoryLandedCostGlRequest.LandedCostId"/>.</summary>
public interface IInventoryLandedCostGlActivity
{
    [Activity(InventoryLandedCostGlPosting.ActivityName)]
    Task PostAsync(InventoryLandedCostGlRequest request);
}
