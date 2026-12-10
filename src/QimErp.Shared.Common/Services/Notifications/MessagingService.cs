namespace QimErp.Shared.Common.Services.Notifications;

public interface IMessagingService
{
    Task SendLoginNotificationAsync(string username, string? phoneNumber, string? email);
    Task SendRegistrationNotificationAsync(string username, string? phoneNumber, string? email);
}

public class MessagingService(
    INotificationWorkflowStarter notificationStarter,
    ILogger<MessagingService> logger)
    : IMessagingService
{
    public async Task SendLoginNotificationAsync(string username, string? phoneNumber, string? email)
    {
        if (!string.IsNullOrEmpty(phoneNumber))
        {
            await notificationStarter.SendAsync(new UnifiedMessageModel
            {
                MessageType = "sms",
                PhoneNumber = phoneNumber,
                Message = $"Hello {username}, you have successfully logged into your QimERP account."
            });
            logger.LogInformation("Queued login SMS");
        }

        if (!string.IsNullOrEmpty(email))
        {
            await notificationStarter.SendEmailAsync(
                email,
                "Login Notification",
                $"Hello {username}, you have successfully logged into your QimERP account.");
            logger.LogInformation("Queued login email");
        }
    }

    public async Task SendRegistrationNotificationAsync(string username, string? phoneNumber, string? email)
    {
        if (!string.IsNullOrEmpty(phoneNumber))
        {
            await notificationStarter.SendAsync(new UnifiedMessageModel
            {
                MessageType = "sms",
                PhoneNumber = phoneNumber,
                Message = $"Hello {username}, your QimERP account has been created successfully."
            });
            logger.LogInformation("Queued registration SMS");
        }

        if (!string.IsNullOrEmpty(email))
        {
            await notificationStarter.SendTemplatedEmailAsync(
                email,
                "Registration Successful",
                "registration-confirmation",
                new Dictionary<string, string>
                {
                    { "UserName", username },
                    { "CurrentYear", DateTime.UtcNow.Year.ToString() }
                });
            logger.LogInformation("Queued registration email");
        }
    }
}
