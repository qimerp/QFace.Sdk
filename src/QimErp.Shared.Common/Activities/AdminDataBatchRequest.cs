namespace QimErp.Shared.Common.Activities;

public sealed class AdminDataBatchRequest
{
    public string TenantId { get; set; } = "";
    public List<AdminDataSyncRequest> Items { get; set; } = [];
    public List<string> SelectedModules { get; set; } = [];
}
