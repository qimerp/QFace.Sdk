namespace QFace.Sdk.SendMessage.Models;

public class SendMessageCommand
{
    public List<string> ToEmails { get; private set; } = new List<string>();

    public List<string> ToPhoneNumbers { get; private set; } = new List<string>();

    public string Subject { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public string Template { get; private set; } = string.Empty;

    public Dictionary<string, string> Replacements { get; private set; } = new Dictionary<string, string>();

    public MessageType MessageType { get; private set; } = MessageType.Email;

    private SendMessageCommand()
    {
    }


    public static SendMessageCommand CreateEmailOnly(string toEmail, string subject, string body)
    {
        var command = new SendMessageCommand
        {
            Subject = subject,
            Body = body,
            MessageType = MessageType.Email
        };
        command.ToEmails.Add(toEmail);
        return command;
    }

    public static SendMessageCommand CreateEmailOnly(List<string> toEmails, string subject, string body)
    {
        return new SendMessageCommand
        {
            ToEmails = toEmails,
            Subject = subject,
            Body = body,
            MessageType = MessageType.Email
        };
    }

    public static SendMessageCommand CreateEmailWithTemplateOnly(
        string toEmail,
        string subject,
        string template,
        Dictionary<string, string> replacements)
    {
        var command = new SendMessageCommand
        {
            Subject = subject,
            Template = template,
            Replacements = replacements,
            MessageType = MessageType.Email
        };
        command.ToEmails.Add(toEmail);
        return command;
    }

    public static SendMessageCommand CreateEmailWithTemplateOnly(
        List<string> toEmails,
        string subject,
        string template,
        Dictionary<string, string> replacements)
    {
        return new SendMessageCommand
        {
            ToEmails = toEmails,
            Subject = subject,
            Template = template,
            Replacements = replacements,
            MessageType = MessageType.Email
        };
    }



    public static SendMessageCommand CreateSMSOnly(string toPhoneNumber, string message)
    {
        var command = new SendMessageCommand
        {
            Body = message,
            MessageType = MessageType.SMS
        };
        command.ToPhoneNumbers.Add(toPhoneNumber);
        return command;
    }

    public static SendMessageCommand CreateSMSOnly(List<string> toPhoneNumbers, string message)
    {
        return new SendMessageCommand
        {
            ToPhoneNumbers = toPhoneNumbers,
            Body = message,
            MessageType = MessageType.SMS
        };
    }

    public static SendMessageCommand CreateSMSWithTemplateOnly(
        string toPhoneNumber,
        string template,
        Dictionary<string, string> replacements)
    {
        var command = new SendMessageCommand
        {
            Template = template,
            Replacements = replacements,
            MessageType = MessageType.SMS
        };
        command.ToPhoneNumbers.Add(toPhoneNumber);
        return command;
    }

    public static SendMessageCommand CreateSMSWithTemplateOnly(
        List<string> toPhoneNumbers,
        string template,
        Dictionary<string, string> replacements)
    {
        return new SendMessageCommand
        {
            ToPhoneNumbers = toPhoneNumbers,
            Template = template,
            Replacements = replacements,
            MessageType = MessageType.SMS
        };
    }



    public static SendMessageCommand CreateBoth(
        string toEmail,
        string toPhoneNumber,
        string subject,
        string body)
    {
        var command = new SendMessageCommand
        {
            Subject = subject,
            Body = body,
            MessageType = MessageType.Both
        };
        command.ToEmails.Add(toEmail);
        command.ToPhoneNumbers.Add(toPhoneNumber);
        return command;
    }

    public static SendMessageCommand CreateBothWithTemplate(
        string toEmail,
        string toPhoneNumber,
        string subject,
        string template,
        Dictionary<string, string> replacements)
    {
        var command = new SendMessageCommand
        {
            Subject = subject,
            Template = template,
            Replacements = replacements,
            MessageType = MessageType.Both
        };
        command.ToEmails.Add(toEmail);
        command.ToPhoneNumbers.Add(toPhoneNumber);
        return command;
    }

}