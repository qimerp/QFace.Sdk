using Temporalio.Activities;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Activities.Operations;

public static class ProductionOrderWipGlPosted
{
    public const string WorkflowType = "ProductionOrderWipGlPostedWorkflow";
    public const string WorkflowTaskQueue = "qimerp-finance-gl-mfg-wip-posted";
    public const string ActivityName = "ProductionOrderWipGlPosted:Operations";
    public const string ActivityTaskQueue = "qimerp-operations-industrial-wip-gl-posted";

    public static string WorkflowId(string tenantId, Guid productionOrderId, int sourceRevision = 1, bool isReversal = false) =>
        isReversal
            ? $"mo-wip-gl-rev-posted-{tenantId}-{productionOrderId:N}-r{sourceRevision}"
            : $"mo-wip-gl-posted-{tenantId}-{productionOrderId:N}-r{sourceRevision}";
}

public class ProductionOrderWipGlPostedRequest
{
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Top level so the activity interceptor scopes the consumer to this company.</summary>
    public string CompanyId { get; set; } = string.Empty;

    public Guid ProductionOrderId { get; set; }
    public int SourceRevision { get; set; } = 1;
    public bool IsReversal { get; set; }
    public bool Succeeded { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? JournalNumber { get; set; }
    public Guid? ReversalJournalEntryId { get; set; }
    public string? ReversalJournalNumber { get; set; }
    public DateOnly? PostedOn { get; set; }

    /// <summary>One of <see cref="ProductionOrderWipGlPostingErrors"/> when <see cref="Succeeded"/> is false.</summary>
    public string? ErrorCode { get; set; }

    /// <summary>A fixed message for the code; never a raw exception message.</summary>
    public string? ErrorMessage { get; set; }
}

[Workflow(ProductionOrderWipGlPosted.WorkflowType)]
public interface IProductionOrderWipGlPostedWorkflow
{
    [WorkflowRun]
    Task RunAsync(ProductionOrderWipGlPostedRequest request);
}

/// <summary>Hosted by Operations on <see cref="ProductionOrderWipGlPosted.ActivityTaskQueue"/>; idempotent by <see cref="ProductionOrderWipGlPostedRequest.ProductionOrderId"/>.</summary>
public interface IProductionOrderWipGlPostedActivity
{
    [Activity(ProductionOrderWipGlPosted.ActivityName)]
    Task ApplyAsync(ProductionOrderWipGlPostedRequest request);
}
