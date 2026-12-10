namespace QimErp.Shared.Common.Activities;

public static class EntitySyncWorkflowId
{
    public static string For(string operation, Guid entityId) =>
        $"{operation}-sync-{entityId:N}-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
}
