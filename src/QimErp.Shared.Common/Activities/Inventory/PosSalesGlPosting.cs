using Temporalio.Activities;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Inventory;

public static class PosSalesGlPosting
{
    public const string WorkflowType = "PosSalesGlPostingWorkflow";
    public const string WorkflowTaskQueue = "qimerp-operations-pos-sales-gl-posting";
    public const string ActivityName = "PostPosSales:Gl";
    public const string ActivityTaskQueue = "qimerp-finance-gl-pos-sales-posting";

    public static string WorkflowId(string tenantId, Guid postingId) =>
        $"pos-sales-gl-{tenantId}-{postingId:N}";
}

public enum PosSalesGlSource
{
    ShiftClose = 1,
    OfficeRefund,
    LateOfflineSale
}

public enum PosTender
{
    Cash = 1,
    Card,
    MobileMoney,
    GiftCard
}

/// <summary>Net revenue (after discounts) for one sales account; refunds are negative. A null SalesAccountId posts to the Sales system account; a non-empty one must be an active tenant Revenue account.</summary>
public record PosSalesGlRevenueLine(string? SalesAccountId, decimal Amount);

/// <summary>Output tax for one tax group; refunds are negative.</summary>
public record PosSalesGlTaxLine(string? TaxGroupId, string TaxName, decimal RatePercent, decimal TaxableBase, decimal TaxAmount);

/// <summary>Amount collected per tender (refunds negative) and the processor fee on it.</summary>
public record PosSalesGlTenderLine(PosTender Tender, decimal Amount, decimal FeeAmount);

/// <summary>
/// Operations POS → Finance GL: one journal per closed shift or per office refund, idempotent by <see cref="PostingId"/>.
/// Every amount has at most 2 dp, and Σ Tenders.Amount must equal Σ Revenue.Amount + Σ Taxes.TaxAmount + <see cref="RoundingAmount"/> exactly.
/// </summary>
public class PosSalesGlPostingRequest
{
    public string TenantId { get; set; } = string.Empty;
    public string CompanyId { get; set; } = string.Empty;
    public List<string>? SelectedModules { get; set; }

    /// <summary>Shift session id for <see cref="PosSalesGlSource.ShiftClose"/>, refund id for <see cref="PosSalesGlSource.OfficeRefund"/>, sale id for <see cref="PosSalesGlSource.LateOfflineSale"/>.</summary>
    public Guid PostingId { get; set; }

    public PosSalesGlSource Source { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public DateOnly PostingDate { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public List<PosSalesGlRevenueLine> Revenue { get; set; } = [];
    public List<PosSalesGlTaxLine> Taxes { get; set; } = [];
    public List<PosSalesGlTenderLine> Tenders { get; set; } = [];
    public decimal RoundingAmount { get; set; }
    public int SaleCount { get; set; }
    public int RefundCount { get; set; }
}

/// <summary>Started by Operations on <see cref="PosSalesGlPosting.WorkflowTaskQueue"/>.</summary>
[Workflow(PosSalesGlPosting.WorkflowType)]
public interface IPosSalesGlPostingWorkflow
{
    [WorkflowRun]
    Task RunAsync(PosSalesGlPostingRequest request);
}

/// <summary>Hosted by Finance on <see cref="PosSalesGlPosting.ActivityTaskQueue"/>; idempotent by <see cref="PosSalesGlPostingRequest.PostingId"/>.</summary>
public interface IPosSalesGlPostingActivity
{
    [Activity(PosSalesGlPosting.ActivityName)]
    Task PostAsync(PosSalesGlPostingRequest request);
}
