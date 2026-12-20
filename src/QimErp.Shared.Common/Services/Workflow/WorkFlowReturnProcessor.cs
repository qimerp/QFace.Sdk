using Microsoft.Extensions.Options;
using QimErp.Shared.Common.Options;
using QimErp.Shared.Common.Services.Notifications;

namespace QimErp.Shared.Common.Services.Workflow;

/// <summary>Sets Returned rather than Rejected; resubmission starts a fresh Temporal workflow instance.</summary>
public class WorkflowReturnProcessor(
    INotificationWorkflowStarter notificationStarter,
    IOptions<FrontendSettings> frontendSettings,
    IOptions<SystemOptions> systemOptions,
    IWorkflowDefinitionProvider definitionProvider,
    ILogger<WorkflowReturnProcessor> logger)
    : IWorkflowReturnProcessor
{
    private readonly FrontendSettings _frontendSettings = frontendSettings.Value;
    private readonly SystemOptions _systemOptions = systemOptions.Value;

    public async Task ProcessReturnRequestAsync<TContext>(
        WorkflowReturnRequestEvent @event,
        TContext context,
        CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        logger.LogInformation("Processing return for WorkflowId={WorkflowId}, EntityType={EntityType}, EntityId={EntityId}",
            @event.WorkflowId, @event.EntityType, @event.EntityId);

        var target = await WorkflowDecisionTargetResolver.ResolveAsync(
            context, definitionProvider, @event.EntityId, @event.EntityType, @event.WorkflowCode, @event.TenantId, cancellationToken);
        var entity = target.Entity;
        var currentStep = WorkflowDecisionTargetResolver.RequireStep(target.Definition, target.WorkflowCode, @event.CurrentState);

        entity.ReturnWorkflow(
            @event.ReturnComment,
            @event.ReturnedBy,
            @event.TriggeredBy,
            @event.UserName);

        if (entity is WorkflowEnabledEntity workflowEnabledEntity)
        {
            workflowEnabledEntity.OnWorkflowReturned(@event.ReturnComment);
        }

        logger.LogInformation("Returning workflow for {EntityType} {EntityId} at step {StepCode}",
            @event.EntityType, target.EntityId, currentStep.StepCode);

        await PublishReturnNotificationsAsync(
            target.Definition.Notifications,
            currentStep.OnRejection,
            @event,
            currentStep.Name,
            entity);

        await WorkflowDecisionTargetResolver.SaveEngineWriteAsync(context, entity, cancellationToken);

        logger.LogInformation("Processed return for WorkflowId={WorkflowId}, Status=Returned", @event.WorkflowId);
    }

    private async Task PublishReturnNotificationsAsync(
        WorkflowNotificationSettings notifications,
        WorkflowStepAction? action,
        WorkflowReturnRequestEvent @event,
        string stepName,
        IWorkflowEnabled entity)
    {
        if (_systemOptions.TemporalOwnsWorkflowNotifications)
        {
            logger.LogDebug("Skipping legacy return publish; Temporal owns workflow notifications");
            return;
        }

        if (notifications == null || !notifications.SendEmailNotifications)
        {
            logger.LogDebug("Email notifications are disabled; skipping return notifications");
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

        if (!string.IsNullOrWhiteSpace(entity.WorkflowInitiatedByEmail))
        {
            recipients.Add(entity.WorkflowInitiatedByEmail);
        }

        recipients = recipients.Distinct(StringComparer.OrdinalIgnoreCase).Where(r => !string.IsNullOrWhiteSpace(r)).ToList();

        if (recipients.Count == 0)
        {
            logger.LogDebug("No recipients for return notifications");
            return;
        }

        logger.LogInformation("Sending return notifications to {RecipientCount} recipients", recipients.Count);

        var entityDisplayName = GetEntityDisplayName(entity);
        var returnedByName = @event.UserName ?? FormatEmailAsName(@event.ReturnedBy) ?? _systemOptions.DefaultUserName;
        var returnedByEmail = @event.ReturnedBy ?? _systemOptions.DefaultSystemEmail;
        var returnedAt = @event.ReturnedAt != default ? @event.ReturnedAt : DateTime.UtcNow;
        var baseUrl = _frontendSettings.BaseUrl;
        var reviewUrl = $"{baseUrl.TrimEnd('/')}/workflow/entity/{@event.EntityType}/{@event.EntityId}/review";

        var replacements = new Dictionary<string, string>
        {
            ["EntityType"] = @event.EntityType ?? "",
            ["EntityName"] = entityDisplayName,
            ["StepName"] = stepName ?? "",
            ["Comments"] = @event.ReturnComment ?? "",
            ["ActorName"] = returnedByName,
            ["ApproverName"] = returnedByName,
            ["ActorEmail"] = returnedByEmail,
            ["WorkflowCode"] = @event.WorkflowCode ?? entity.WorkflowCode?.Replace("-", " ") ?? _systemOptions.DefaultWorkflowCodeDisplayName,
            ["RequesterName"] = entity.WorkflowInitiatedByName ?? FormatEmailAsName(entity.WorkflowInitiatedByEmail) ?? _systemOptions.DefaultRequesterName,
            ["Date"] = returnedAt.ToString("MMMM dd, yyyy"),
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
                    Subject = $"Returned for Edit: {entityDisplayName}",
                    TemplateCode = "WorkflowReturned",
                    Replacements = replacements,
                    MessageId = Guid.CreateVersion7().ToString(),
                    CorrelationId = @event.WorkflowId,
                    Metadata = new Dictionary<string, string>
                    {
                        ["SourceModule"] = "Workflow",
                        ["SourceEntityType"] = @event.EntityType ?? "",
                        ["SourceEntityId"] = @event.EntityId ?? "",
                        ["NotificationType"] = "WorkflowReturned"
                    }
                };

                await notificationStarter.SendAsync(message);
                logger.LogInformation("Sent return notification {MessageId}", message.MessageId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send return notification for WorkflowId={WorkflowId}", @event.WorkflowId);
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
