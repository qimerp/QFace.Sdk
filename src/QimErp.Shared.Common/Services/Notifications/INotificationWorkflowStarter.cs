namespace QimErp.Shared.Common.Services.Notifications;

public interface INotificationWorkflowStarter
{
    Task SendAsync(UnifiedMessageModel model);

    Task SendEmailAsync(
        string toEmail,
        string subject,
        string body,
        Dictionary<string, string>? metadata = null);

    Task SendTemplatedEmailAsync(
        string toEmail,
        string subject,
        string templateCode,
        Dictionary<string, string> replacements,
        Dictionary<string, string>? metadata = null);

    /// <summary>Catalog-validated: tokens must match the template's strict contract.</summary>
    Task SendTemplatedEmailAsync(
        TemplatedEmailRequest request,
        Dictionary<string, string>? metadata = null);
}
