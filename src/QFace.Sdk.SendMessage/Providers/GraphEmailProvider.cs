namespace QFace.Sdk.SendMessage.Providers;

public class GraphEmailProvider : IEmailProvider
{
    private readonly ILogger<GraphEmailProvider> _logger;
    private readonly EmailConfig _config;
    private GraphServiceClient? _graphClient;
    private bool _isConfigured;

    public string ProviderName => "Microsoft Graph";

    public GraphEmailProvider(IOptions<MessageConfig> options, ILogger<GraphEmailProvider> logger)
    {
        _logger = logger;
        _config = options.Value.Email;
        Initialize().GetAwaiter().GetResult();
    }

    public Task<bool> Initialize()
    {
        try
        {
            if (_config.Provider?.ToUpperInvariant() != "GRAPH")
            {
                _logger.LogInformation("Graph provider not selected (Provider: {Provider})", _config.Provider);
                _isConfigured = false;
                return Task.FromResult(false);
            }

            if (string.IsNullOrEmpty(_config.TenantId) ||
                string.IsNullOrEmpty(_config.ClientId) ||
                string.IsNullOrEmpty(_config.ClientSecret))
            {
                _logger.LogWarning("Graph provider not fully configured. Missing TenantId, ClientId, or ClientSecret");
                _isConfigured = false;
                return Task.FromResult(false);
            }

            var sendAsUser = !string.IsNullOrEmpty(_config.SendAsUser)
                ? _config.SendAsUser
                : _config.FromEmail;

            if (string.IsNullOrEmpty(sendAsUser))
            {
                _logger.LogWarning("Graph provider requires FromEmail or SendAsUser");
                _isConfigured = false;
                return Task.FromResult(false);
            }

            var credential = new ClientSecretCredential(
                _config.TenantId,
                _config.ClientId,
                _config.ClientSecret
            );

            _graphClient = new GraphServiceClient(credential);
            _isConfigured = true;

            _logger.LogInformation("Microsoft Graph provider configured. Sending as: {SendAsUser}", sendAsUser);
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing Microsoft Graph provider: {Message}", ex.Message);
            _isConfigured = false;
            return Task.FromResult(false);
        }
    }

    public async Task<bool> SendEmailAsync(List<string> toEmail, string subject, string body)
    {
        if (!_isConfigured || _graphClient == null)
        {
            _logger.LogError("Cannot send email: Graph provider not properly configured");
            return false;
        }

        try
        {
            var sendAsUser = !string.IsNullOrEmpty(_config.SendAsUser) 
                ? _config.SendAsUser 
                : _config.FromEmail;

            _logger.LogInformation("Sending email via Microsoft Graph to {RecipientCount} recipients", toEmail.Count);

            var message = new Message
            {
                Subject = subject,
                Body = new ItemBody
                {
                    ContentType = BodyType.Html,
                    Content = body
                },
                // SendAsUser must be the mailbox's primary address; Graph may override From with the mailbox owner.
                From = new Recipient
                {
                    EmailAddress = new EmailAddress
                    {
                        Address = _config.FromEmail,
                        Name = _config.FromName
                    }
                },
                ToRecipients = toEmail.Select(email => new Recipient
                {
                    EmailAddress = new EmailAddress
                    {
                        Address = email
                    }
                }).ToList()
            };

            await _graphClient.Users[sendAsUser]
                .SendMail
                .PostAsync(new Microsoft.Graph.Users.Item.SendMail.SendMailPostRequestBody
                {
                    Message = message,
                    SaveToSentItems = true
                });

            _logger.LogInformation("Email sent via Microsoft Graph to {RecipientCount} recipients", toEmail.Count);
            return true;
        }
        catch (Microsoft.Graph.Models.ODataErrors.ODataError odataError)
        {
            _logger.LogError(odataError, "Graph API error {ErrorCode} sending email to {RecipientCount} recipients",
                odataError.Error?.Code, toEmail.Count);
            if (odataError.Error?.Code == "Authorization_RequestDenied")
            {
                _logger.LogError("Graph denied Mail.Send for the configured sender; check admin consent and that the mailbox exists");
            }
            
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error sending email via Microsoft Graph to {RecipientCount} recipients", toEmail.Count);
            return false;
        }
    }
}
