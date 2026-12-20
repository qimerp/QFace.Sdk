namespace QimErp.Shared.Common.Services.Notifications;

/// <summary>Carried through Temporal history; keep under about 5 MB to stay within Graph API limits.</summary>
public sealed class EmailAttachment
{
    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public required byte[] Content { get; init; }
}
