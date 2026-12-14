using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Temporalio.Workflows;

namespace QimErp.Shared.Common.Services.Notifications.Unified;

public static class UnifiedNotificationConstants
{
    public const string WorkflowType = "UnifiedNotificationWorkflow";
    public const string TaskQueue = "qimerp-platform-unified-notifications";

    public static string WorkflowId(string tenantId, string eventKey, string occurrenceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(occurrenceId);

        var hash = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId.Trim()}|{eventKey.Trim()}|{occurrenceId.Trim()}")));
        return $"unified-notify-{hash[..32]}";
    }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationEventTier
{
    Mandatory,
    CompanyConfigurable,
    SocialOptional
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationDeliveryMode
{
    Instant,
    SmartEmail,
    Bundled5m,
    DailyDigest
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationChannelKind
{
    InApp,
    Email,
    Chat,
    Sms,
    Push
}

public sealed record UnifiedNotificationActor(
    Guid? EmployeeId,
    string? UserId,
    string Name,
    string? Email,
    string? AvatarUrl);

public sealed record UnifiedNotificationRecipient(
    string? UserId,
    Guid? EmployeeId,
    string? Email,
    string? Name);

/// <summary>TenantId travels exclusively in the Temporal tenant header, never in the workflow payload.</summary>
public sealed record UnifiedNotificationRequest
{
    public string EventKey { get; init; } = string.Empty;
    public string OccurrenceId { get; init; } = string.Empty;
    public string? CompanyId { get; init; }
    public string SourceModule { get; init; } = string.Empty;
    public string SourceEntityType { get; init; } = string.Empty;
    public string SourceEntityId { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Body { get; init; }
    public string? DeepLinkPath { get; init; }
    public string? GroupKey { get; init; }
    public string? DedupKey { get; init; }
    public bool? ActionRequired { get; init; }
    public UnifiedNotificationActor? Actor { get; init; }
    public IReadOnlyList<UnifiedNotificationRecipient> Recipients { get; init; } = [];
    public string? EmailIntentKey { get; init; }
    public int EmailIntentVersion { get; init; } = 1;
    public IReadOnlyDictionary<string, string>? TemplateVariables { get; init; }
    public string? AudienceRoleOrPermission { get; init; }
    public IReadOnlyList<Guid>? ExcludedEmployeeIds { get; init; }
    public IReadOnlyList<string>? ExcludedUserIds { get; init; }
    public IReadOnlyList<NotificationChannelKind>? AlreadyDispatchedChannels { get; init; }
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}

[Workflow(UnifiedNotificationConstants.WorkflowType)]
public interface IUnifiedNotificationWorkflow
{
    [WorkflowRun]
    Task RunAsync(UnifiedNotificationRequest request);
}
