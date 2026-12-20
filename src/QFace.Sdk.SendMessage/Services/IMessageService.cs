namespace QFace.Sdk.SendMessage.Services;

public interface IMessageService
{
    Task<bool> SendEmailAsync(List<string> toEmail, string subject, string body);

    Task<bool> SendEmailWithTemplateAsync(List<string> toEmail, string subject, string template, 
        Dictionary<string, string> replacements);

    Task<bool> SendSmsAsync(List<string> toPhoneNumbers, string message);

    Task<bool> SendSmsWithTemplateAsync(List<string> toPhoneNumbers, string template, 
        Dictionary<string, string> replacements);

    Task<bool> SendBothAsync(List<string> toEmail, List<string> toPhoneNumbers, 
        string subject, string body);

    Task<bool> ProcessMessageCommandAsync(SendMessageCommand command);
}