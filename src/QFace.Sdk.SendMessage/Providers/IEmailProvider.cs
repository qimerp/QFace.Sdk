namespace QFace.Sdk.SendMessage.Providers;

public interface IEmailProvider
{
    string ProviderName { get; }

    Task<bool> Initialize();

    Task<bool> SendEmailAsync(List<string> toEmail, string subject, string body);
}