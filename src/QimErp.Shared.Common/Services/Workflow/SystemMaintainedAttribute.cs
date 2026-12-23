namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>
/// A total the system keeps up to date, such as cost to date. A save that changes nothing else is not an edit: it is allowed
/// while the document waits for approval and starts no update approval. Never use it on a value people enter or approvers decide on.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SystemMaintainedAttribute : Attribute;
