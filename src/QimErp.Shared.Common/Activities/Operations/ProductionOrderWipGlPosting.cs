using Temporalio.Activities;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Operations;

public static class ProductionOrderWipGlPosting
{
    public const string WorkflowType = "ProductionOrderWipGlWorkflow";
    public const string WorkflowTaskQueue = "qimerp-operations-industrial-wip-gl";
    public const string ActivityName = "PostProductionOrderWip:Gl";
    public const string ReverseActivityName = "ReverseProductionOrderWip:Gl";
    public const string ActivityTaskQueue = "qimerp-finance-gl-mfg-wip-posting";

    public static string WorkflowId(string tenantId, Guid productionOrderId, int sourceRevision = 1, bool isReversal = false) =>
        isReversal
            ? $"mo-wip-gl-rev-{tenantId}-{productionOrderId:N}-r{sourceRevision}"
            : $"mo-wip-gl-{tenantId}-{productionOrderId:N}-r{sourceRevision}";
}

/// <summary>Fixed <see cref="ProductionOrderWipGlPostedRequest.ErrorCode"/> values for failed manufacturing WIP GL postings.</summary>
public static class ProductionOrderWipGlPostingErrors
{
    public const string PeriodClosed = "Gl.PeriodClosed";
    public const string AccountUnmapped = "Gl.AccountUnmapped";
    public const string AccountInvalid = "Gl.AccountInvalid";
    public const string CurrencyMismatch = "Gl.CurrencyMismatch";
    public const string Unbalanced = "MfgWip.Unbalanced";
    public const string InvalidAmount = "MfgWip.InvalidAmount";
    public const string JournalNotFound = "Gl.JournalNotFound";
    public const string ReversalNotAllowed = "Gl.ReversalNotAllowed";
}

/// <summary>Operations → Finance GL: post or reverse a manufacturing production order WIP reconciliation journal.</summary>
public class ProductionOrderWipGlPostingRequest
{
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Top level so the activity interceptor scopes the consumer to this company.</summary>
    public string CompanyId { get; set; } = string.Empty;

    public Guid ProductionOrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string JournalReference { get; set; } = string.Empty;
    public int SourceRevision { get; set; } = 1;
    public DateOnly PostingDate { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal MaterialCost { get; set; }
    public decimal LabourCost { get; set; }
    public decimal OverheadCost { get; set; }
    public decimal ScrapCost { get; set; }
    public decimal FinishedGoodsCost { get; set; }
    public string CorrelationKey { get; set; } = string.Empty;

    public bool IsReversal { get; set; }
    public Guid? OriginalJournalEntryId { get; set; }
    public string? ReversalReason { get; set; }
    public DateOnly? ReversalDate { get; set; }

    public Guid? FinishedGoodsAccountId { get; set; }
    public Guid? ScrapAccountId { get; set; }
    public Guid? WipAccountId { get; set; }
}

[Workflow(ProductionOrderWipGlPosting.WorkflowType)]
public interface IProductionOrderWipGlWorkflow
{
    [WorkflowRun]
    Task RunAsync(ProductionOrderWipGlPostingRequest request);
}

/// <summary>Hosted by Finance on <see cref="ProductionOrderWipGlPosting.ActivityTaskQueue"/>; idempotent by <see cref="ProductionOrderWipGlPostingRequest.ProductionOrderId"/> and replies through <see cref="IProductionOrderWipGlPostedWorkflow"/>.</summary>
public interface IProductionOrderWipGlPostingActivity
{
    [Activity(ProductionOrderWipGlPosting.ActivityName)]
    Task PostAsync(ProductionOrderWipGlPostingRequest request);

    [Activity(ProductionOrderWipGlPosting.ReverseActivityName)]
    Task ReverseAsync(ProductionOrderWipGlPostingRequest request);
}
