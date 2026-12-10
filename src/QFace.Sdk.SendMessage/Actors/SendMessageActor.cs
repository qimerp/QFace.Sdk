namespace QFace.Sdk.SendMessage.Actors;

/// <summary>
/// Actor for handling message sending operations (email and SMS)
/// </summary>
public class SendMessageActor : BaseActor
{
    private readonly ILogger<SendMessageActor> _logger;
    private readonly IEmailProvider _emailProvider;
    private readonly ISmsProvider _smsProvider;

    public SendMessageActor(
        ILogger<SendMessageActor> logger, 
        IEmailProvider emailProvider, 
        ISmsProvider smsProvider)
    {
        _logger = logger;
        _emailProvider = emailProvider;
        _smsProvider = smsProvider;
            
        // Register message handler
        Receive<SendMessageCommand>(HandleSendMessage);
    }

    /// <summary>
    /// Creates props for dependency injection
    /// </summary>
    public static Props Create(
        ILogger<SendMessageActor> logger,
        IEmailProvider emailProvider,
        ISmsProvider smsProvider)
    {
        return Props.Create(() => new SendMessageActor(logger, emailProvider, smsProvider));
    }

    /// <summary>
    /// Handles the SendMessageCommand for both email and SMS delivery
    /// </summary>
    /// <param name="command">The message command to process</param>
    private void HandleSendMessage(SendMessageCommand command)
    {
        try
        {
            _logger.LogInformation("Received message command of type {MessageType}", command.MessageType);

            switch (command.MessageType)
            {
                case MessageType.Email:
                    HandleEmailSend(command);
                    break;
                        
                case MessageType.SMS:
                    HandleSmsSend(command);
                    break;
                        
                case MessageType.Both:
                    HandleDualChannelSend(command);
                    break;
                    
                default:
                    _logger.LogWarning("Unknown message type: {MessageType}", command.MessageType);
                    break;
            }
                
            _logger.LogInformation("Finished processing message command of type {MessageType}", command.MessageType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while processing message command");
        }
    }

    private void HandleEmailSend(SendMessageCommand command)
    {
        try
        {
            _logger.LogInformation("Starting email send to {RecipientCount} recipients", command.ToEmails.Count);

            if (string.IsNullOrEmpty(command.Template))
            {
                _emailProvider.SendEmailAsync(command.ToEmails, command.Subject, command.Body)
                    .GetAwaiter().GetResult();
                _logger.LogInformation("Email sent to {RecipientCount} recipients", command.ToEmails.Count);
            }
            else
            {
                var formattedBody = ReplacePlaceholders(command.Template, command.Replacements);
                _emailProvider.SendEmailAsync(command.ToEmails, command.Subject, formattedBody)
                    .GetAwaiter().GetResult();
                _logger.LogInformation("Templated email sent to {RecipientCount} recipients", command.ToEmails.Count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {RecipientCount} recipients", command.ToEmails.Count);
        }
    }

    private void HandleSmsSend(SendMessageCommand command)
    {
        try
        {
            _logger.LogInformation("Starting SMS send to {RecipientCount} recipients", command.ToPhoneNumbers.Count);

            if (string.IsNullOrEmpty(command.Template))
            {
                var (success, response) = _smsProvider.SendSmsAsync(command.ToPhoneNumbers, command.Body)
                    .GetAwaiter().GetResult();

                if (success)
                    _logger.LogInformation("SMS sent for {RecipientCount} recipients", command.ToPhoneNumbers.Count);
                else
                    _logger.LogWarning("SMS failed for {RecipientCount} recipients", command.ToPhoneNumbers.Count);
            }
            else
            {
                var formattedMessage = ReplacePlaceholders(command.Template, command.Replacements);
                var (success, response) = _smsProvider.SendSmsAsync(command.ToPhoneNumbers, formattedMessage)
                    .GetAwaiter().GetResult();

                if (success)
                    _logger.LogInformation("Templated SMS sent for {RecipientCount} recipients", command.ToPhoneNumbers.Count);
                else
                    _logger.LogWarning("Templated SMS failed for {RecipientCount} recipients", command.ToPhoneNumbers.Count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMS to {RecipientCount} recipients", command.ToPhoneNumbers.Count);
        }
    }

    private void HandleDualChannelSend(SendMessageCommand command)
    {
        _logger.LogInformation("Starting dual-channel message to {EmailCount} emails and {PhoneCount} phones", command.ToEmails.Count, command.ToPhoneNumbers.Count);
                            
        try
        {
            if (string.IsNullOrEmpty(command.Template))
            {
                _emailProvider.SendEmailAsync(command.ToEmails, command.Subject, command.Body)
                    .GetAwaiter().GetResult();
                _logger.LogInformation("Email part sent successfully");

                var (success, response) = _smsProvider.SendSmsAsync(command.ToPhoneNumbers, command.Body)
                    .GetAwaiter().GetResult();

                if (success)
                    _logger.LogInformation("SMS part sent");
                else
                    _logger.LogWarning("SMS part failed");
            }
            else
            {
                var formattedContent = ReplacePlaceholders(command.Template, command.Replacements);

                _emailProvider.SendEmailAsync(command.ToEmails, command.Subject, formattedContent)
                    .GetAwaiter().GetResult();
                _logger.LogInformation("Templated email part sent successfully");

                var (success, response) = _smsProvider.SendSmsAsync(command.ToPhoneNumbers, formattedContent)
                    .GetAwaiter().GetResult();

                if (success)
                    _logger.LogInformation("Templated SMS part sent");
                else
                    _logger.LogWarning("Templated SMS part failed");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending dual-channel message");
        }
    }
        
    private string ReplacePlaceholders(string template, Dictionary<string, string> replacements)
    {
        try
        {
            foreach (var replacement in replacements)
            {
                template = Regex.Replace(template, 
                    $"{{{{{replacement.Key}}}}}", 
                    replacement.Value, 
                    RegexOptions.IgnoreCase);
            }
            return template;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error replacing placeholders in template");
            return template; // Return raw if failed
        }
    }
}
