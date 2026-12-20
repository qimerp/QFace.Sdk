using System.Text.Json.Serialization;

namespace QimErp.Shared.Common.Events;

public class UnifiedMessageModel
{
    [JsonRequired]
    public string MessageType { get; set; } = string.Empty;

    public string ToEmail { get; set; } = string.Empty;
    public List<string> ToEmails { get; set; } = [];
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;

    public string Template { get; set; } = string.Empty;
    /// <summary>Template name without extension; ignored when <see cref="Template"/> already holds rendered HTML.</summary>
    public string? TemplateCode { get; set; }
    // Persisted in plaintext in Temporal history; never put tokens, passwords or reset links here.
    public Dictionary<string, string> Replacements { get; set; } = new();

    public string PhoneNumber { get; set; } = string.Empty;
    public List<string> PhoneNumbers { get; set; } = [];
    public string Message { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string MessageId { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public Dictionary<string, string> Metadata { get; set; } = new();

    /// <summary>Owning tenant; stamped from the ambient tenant when unset, and the send fails closed if still empty.</summary>
    public string TenantId { get; set; } = string.Empty;

    /// <summary>Serialised through Temporal history; keep each attachment under 5 MB.</summary>
    public List<QimErp.Shared.Common.Services.Notifications.EmailAttachment>? Attachments { get; set; }
    
    public long Timestamp { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}