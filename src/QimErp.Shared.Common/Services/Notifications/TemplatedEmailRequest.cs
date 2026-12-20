namespace QimErp.Shared.Common.Services.Notifications;

/// <summary>Callers supply the template code and every content token; the service merges infrastructure defaults only.</summary>
public sealed record TemplatedEmailRequest
{
    public required string ToEmail { get; init; }
    public required string Subject { get; init; }
    public required string TemplateCode { get; init; }
    public required IReadOnlyDictionary<string, string> Tokens { get; init; }
    public Dictionary<string, string>? Metadata { get; init; }
    public List<EmailAttachment>? Attachments { get; init; }
}
