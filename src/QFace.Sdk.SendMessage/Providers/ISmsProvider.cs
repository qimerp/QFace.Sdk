namespace QFace.Sdk.SendMessage.Providers;

public interface ISmsProvider
{
    Task<(bool Success, string ResponseContent)> SendSmsAsync(List<string> phoneNumbers, string message);
}