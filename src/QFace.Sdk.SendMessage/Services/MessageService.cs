namespace QFace.Sdk.SendMessage.Services;

public class MessageService : IMessageService
{
    private readonly ILogger<MessageService> _logger;
    private readonly IActorService _actorService;

    public MessageService(
        ILogger<MessageService> logger,
        IActorService actorService)
    {
        _logger = logger;
        _actorService = actorService;
    }

    /// <inheritdoc />
    public Task<bool> SendEmailAsync(List<string> toEmail, string subject, string body)
    {
        try
        {
            _logger.LogInformation("Creating email request to {RecipientCount} recipients", toEmail.Count);
                
            var command = SendMessageCommand.CreateEmailOnly(toEmail, subject, body);
            _actorService.Tell<SendMessageActor>(command);
                
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating email request");
            return Task.FromResult(false);
        }
    }

    /// <inheritdoc />
    public Task<bool> SendEmailWithTemplateAsync(List<string> toEmail, string subject, 
        string template, Dictionary<string, string> replacements)
    {
        try
        {
            _logger.LogInformation("Creating templated email request to {RecipientCount} recipients", toEmail.Count);
                
            var command = SendMessageCommand.CreateEmailWithTemplateOnly(toEmail, subject, template, replacements);
            _actorService.Tell<SendMessageActor>(command);
                
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating templated email request");
            return Task.FromResult(false);
        }
    }

    /// <inheritdoc />
    public Task<bool> SendSmsAsync(List<string> toPhoneNumbers, string message)
    {
        try
        {
            _logger.LogInformation("Creating SMS request to {RecipientCount} recipients", toPhoneNumbers.Count);
                
            var command = SendMessageCommand.CreateSMSOnly(toPhoneNumbers, message);
            _actorService.Tell<SendMessageActor>(command);
                
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating SMS request");
            return Task.FromResult(false);
        }
    }

    /// <inheritdoc />
    public Task<bool> SendSmsWithTemplateAsync(List<string> toPhoneNumbers, string template, 
        Dictionary<string, string> replacements)
    {
        try
        {
            _logger.LogInformation("Creating templated SMS request to {RecipientCount} recipients", toPhoneNumbers.Count);
                
            var command = SendMessageCommand.CreateSMSWithTemplateOnly(toPhoneNumbers, template, replacements);
            _actorService.Tell<SendMessageActor>(command);
                
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating templated SMS request");
            return Task.FromResult(false);
        }
    }

    /// <inheritdoc />
    public Task<bool> SendBothAsync(List<string> toEmail, List<string> toPhoneNumbers, 
        string subject, string body)
    {
        try
        {
            _logger.LogInformation("Creating dual-channel message");
                
            var command = SendMessageCommand.CreateBoth(toEmail[0], toPhoneNumbers[0], subject, body);
            _actorService.Tell<SendMessageActor>(command);
                
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating dual-channel message");
            return Task.FromResult(false);
        }
    }

    /// <inheritdoc />
    public Task<bool> ProcessMessageCommandAsync(SendMessageCommand command)
    {
        try
        {
            _logger.LogInformation("Processing message command via actor");
            _actorService.Tell<SendMessageActor>(command);
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing message command");
            return Task.FromResult(false);
        }
    }
}