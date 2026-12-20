namespace QFace.Sdk.SendMessage.Models;

public class EmailConfig
{
    /// <summary>SMTP or Graph.</summary>
    public string Provider { get; set; } = "SMTP";
    
    public string SmtpServer { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string SmtpUser { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;

    public string TenantId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string SendAsUser { get; set; } = string.Empty;

    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
    public bool IsLocalHost { get; set; } = false;
}

public class SmsConfig
{
    public string Endpoint { get; set; } = "https://api.smsonlinegh.com/v5/sms/send";

    public string ApiKey { get; set; } = string.Empty;

    public string Sender { get; set; } = "TEST";
}

public class MessageConfig
{
    public EmailConfig Email { get; set; } = new EmailConfig();
    public SmsConfig SMS { get; set; } = new SmsConfig();
}