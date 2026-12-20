using Microsoft.Extensions.Options;
using QimErp.Shared.Common.Options;
using QimErp.Shared.Common.Services.Notifications;

namespace QimErp.Shared.Common.Services.Workflow;

public class WorkflowRejectionProcessor(
    INotificationWorkflowStarter notificationStarter,
    IOptions<FrontendSettings> frontendSettings,
    IOptions<SystemOptions> systemOptions,
    IWorkflowDefinitionProvider definitionProvider,
    ILogger<WorkflowRejectionProcessor> logger)
    : IWorkflowRejectionProcessor
{
    private readonly FrontendSettings _frontendSettings = frontendSettings.Value;
    private readonly SystemOptions _systemOptions = systemOptions.Value;

    public async Task ProcessRejectionRequestAsync<TContext>(
        WorkflowRejectionRequestEvent @event,
        TContext context,
        CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        logger.LogInformation("Processing rejection for WorkflowId={WorkflowId}, EntityType={EntityType}, EntityId={EntityId}",
            @event.WorkflowId, @event.EntityType, @event.EntityId);

        var target = await WorkflowDecisionTargetResolver.ResolveAsync(
            context, definitionProvider, @event.EntityId, @event.EntityType, @event.WorkflowCode, @event.TenantId, cancellationToken);
        var entity = target.Entity;
        var currentStep = WorkflowDecisionTargetResolver.RequireStep(target.Definition, target.WorkflowCode, @event.CurrentState);

        entity.RejectWorkflow(
            @event.RejectedBy,
            @event.TriggeredBy,
            @event.UserName,
            @event.RejectionReason);

        if (entity is WorkflowEnabledEntity workflowEnabledEntity)
        {
            workflowEnabledEntity.OnWorkflowRejected(@event.RejectionReason);
        }

        logger.LogInformation("Rejecting workflow for {EntityType} {EntityId} at step {StepCode}",
            @event.EntityType, target.EntityId, currentStep.StepCode);

        await PublishRejectionNotificationsAsync(
            target.Definition.Notifications,
            currentStep.OnRejection,
            @event,
            currentStep.Name,
            entity);

        await WorkflowDecisionTargetResolver.SaveEngineWriteAsync(context, entity, cancellationToken);

        logger.LogInformation("Processed rejection for WorkflowId={WorkflowId}, Status=Rejected", @event.WorkflowId);
    }

    private async Task PublishRejectionNotificationsAsync(
        WorkflowNotificationSettings notifications,
        WorkflowStepAction? action,
        WorkflowRejectionRequestEvent @event,
        string stepName,
        IWorkflowEnabled entity)
    {
        if (_systemOptions.TemporalOwnsWorkflowNotifications)
        {
            logger.LogDebug("Skipping legacy rejection publish; Temporal owns workflow notifications");
            return;
        }

        if (notifications == null || !notifications.SendEmailNotifications)
        {
            logger.LogDebug("Email notifications are disabled; skipping rejection notifications");
            return;
        }

        var recipients = new List<string>();

        if (action?.SendEmailTo != null && action.SendEmailTo.Count > 0)
        {
            recipients.AddRange(action.SendEmailTo);
        }

        if (notifications.OnRejection.Count > 0)
        {
            recipients.AddRange(notifications.OnRejection);
        }

        if (@event.ReturnToOriginator && !string.IsNullOrWhiteSpace(entity.WorkflowInitiatedByEmail))
        {
            recipients.Add(entity.WorkflowInitiatedByEmail);
        }

        recipients = recipients.Distinct(StringComparer.OrdinalIgnoreCase).Where(r => !string.IsNullOrWhiteSpace(r)).ToList();

        if (recipients.Count == 0)
        {
            logger.LogDebug("No recipients for rejection notifications");
            return;
        }

        logger.LogInformation("Sending rejection notifications to {RecipientCount} recipients", recipients.Count);

        var entityDisplayName = GetEntityDisplayName(entity);
        var rejectedByName = @event.UserName ?? FormatEmailAsName(@event.RejectedBy) ?? _systemOptions.DefaultUserName;
        var rejectedByEmail = @event.RejectedBy ?? _systemOptions.DefaultSystemEmail;
        var rejectedAt = @event.RejectedAt != default ? @event.RejectedAt : DateTime.UtcNow;
        var baseUrl = _frontendSettings.BaseUrl;
        var reviewUrl = $"{baseUrl.TrimEnd('/')}/workflow/entity/{@event.EntityType}/{@event.EntityId}/review";

        var replacements = new Dictionary<string, string>
        {
            ["EntityType"] = @event.EntityType ?? "",
            ["EntityName"] = entityDisplayName,
            ["StepName"] = stepName ?? "",
            ["Comments"] = @event.RejectionReason ?? "",
            ["ActorName"] = rejectedByName,
            ["ApproverName"] = rejectedByName,
            ["ActorEmail"] = rejectedByEmail,
            ["WorkflowCode"] = @event.WorkflowCode ?? entity.WorkflowCode?.Replace("-", " ") ?? _systemOptions.DefaultWorkflowCodeDisplayName,
            ["RequesterName"] = entity.WorkflowInitiatedByName ?? FormatEmailAsName(entity.WorkflowInitiatedByEmail) ?? _systemOptions.DefaultRequesterName,
            ["Date"] = rejectedAt.ToString("MMMM dd, yyyy"),
            ["ReviewUrl"] = reviewUrl,
            ["Year"] = DateTime.UtcNow.Year.ToString()
        };

        foreach (var recipient in recipients)
        {
            try
            {
                var message = new UnifiedMessageModel
                {
                    MessageType = "templated_email",
                    ToEmail = recipient,
                    Subject = $"Request Needs Attention: {entityDisplayName} - Rejected",
                    TemplateCode = "WorkflowRejection",
                    Replacements = replacements,
                    MessageId = Guid.CreateVersion7().ToString(),
                    CorrelationId = @event.WorkflowId,
                    Metadata = new Dictionary<string, string>
                    {
                        ["SourceModule"] = "Workflow",
                        ["SourceEntityType"] = @event.EntityType ?? "",
                        ["SourceEntityId"] = @event.EntityId ?? "",
                        ["NotificationType"] = "WorkflowRejection"
                    }
                };

                await notificationStarter.SendAsync(message);
                logger.LogInformation("Sent rejection notification {MessageId}", message.MessageId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send rejection notification for WorkflowId={WorkflowId}", @event.WorkflowId);
            }
        }
    }

    private static string GetEntityDisplayName(IWorkflowEnabled entity)
    {
        var entityType = entity.GetType();
        var nameProperty = entityType.GetProperty("Name", BindingFlags.Public | BindingFlags.Instance);
        if (nameProperty != null)
        {
            var nameValue = nameProperty.GetValue(entity);
            if (nameValue != null && !string.IsNullOrWhiteSpace(nameValue.ToString()))
            {
                return nameValue.ToString()!;
            }
        }

        var titleProperty = entityType.GetProperty("Title", BindingFlags.Public | BindingFlags.Instance);
        if (titleProperty != null)
        {
            var titleValue = titleProperty.GetValue(entity);
            if (titleValue != null && !string.IsNullOrWhiteSpace(titleValue.ToString()))
            {
                return titleValue.ToString()!;
            }
        }

        return entity.EntityType;
    }

    private static string? FormatEmailAsName(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        if (!email.Contains('@'))
            return null;

        var localPart = email.Split('@')[0];

        var formatted = localPart
            .Replace('.', ' ')
            .Replace('_', ' ')
            .Replace('-', ' ');

        var words = formatted.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var capitalized = string.Join(" ", words.Select(w =>
            w.Length > 0 ? char.ToUpperInvariant(w[0]) + w.Substring(1).ToLowerInvariant() : w));

        return capitalized;
    }
}
