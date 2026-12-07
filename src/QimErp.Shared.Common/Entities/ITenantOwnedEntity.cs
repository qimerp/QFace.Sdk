namespace QimErp.Shared.Common.Entities;

/// <summary>
/// Rows always belong to one tenant and are never global: the query filter drops the <c>IsGlobal</c> arm
/// so tenant-leading indexes apply, and saving a global row throws. Declare it on the root entity type.
/// </summary>
public interface ITenantOwnedEntity
{
}
