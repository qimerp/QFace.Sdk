using QFace.Sdk.ActorSystems;

namespace Demo.ActorSystems.Api.Actors;

public class TestActor : BaseActor
{
    private readonly ILogger<TestActor> _logger;

    public TestActor(ILogger<TestActor> logger)
    {
        _logger = logger;

        Receive<string>(message =>
        {
            _logger.LogInformation("Received message: {Message}", message);
        });
    }
}

public class UserActor : BaseActor
{
    private readonly ILogger<UserActor> _logger;

    public UserActor(ILogger<UserActor> logger)
    {
        _logger = logger;

        Receive<UserMessage>(_ => _logger.LogInformation("User actor processed a user message"));
    }
}

public class MultiPurposeActor : BaseActor
{
    private readonly ILogger<MultiPurposeActor> _logger;

    public MultiPurposeActor(ILogger<MultiPurposeActor> logger)
    {
        _logger = logger;

        Receive<string>(message => _logger.LogInformation("String message of length {Length}", message.Length));
        Receive<UserMessage>(_ => _logger.LogInformation("User message received"));
        Receive<EmailMessage>(_ => _logger.LogInformation("Email message received"));
        Receive<int>(number => _logger.LogInformation("Number message: {Number}", number));
        Receive<CommandMessage>(command => _logger.LogInformation("Command message: {Command}", command.Command));
    }
}

public record UserMessage(string Name, string Email);
public record EmailMessage(string ToEmail, string Subject, string Body);
public record CommandMessage(string Command, string Data);
