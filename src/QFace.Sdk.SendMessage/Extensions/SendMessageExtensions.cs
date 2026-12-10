namespace QFace.Sdk.SendMessage.Extensions;

public static class SendMessageExtensions
{
    public static IServiceCollection AddMessagingServices(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<ActorConfig>? configureActorSystem = null)
    {
        services.Configure<MessageConfig>(configuration.GetSection("MessageSettings"));
            
        var messageConfig = configuration.GetSection("MessageSettings").Get<MessageConfig>();
        var emailProvider = messageConfig?.Email?.Provider?.ToUpperInvariant();
        
        if (emailProvider == "GRAPH")
        {
            services.AddSingleton<IEmailProvider, GraphEmailProvider>();
        }
        else
        {
            services.AddSingleton<IEmailProvider, SmtpEmailProvider>();
        }
        
        services.AddSingleton<ISmsProvider, RestSmsProvider>();
            
        services.AddScoped<IMessageService, MessageService>();
            
        RegisterActorSystem(services, configureActorSystem);
            
        return services;
    }
        
    private static void RegisterActorSystem(
        IServiceCollection services,
        Action<ActorConfig>? configureActorSystem)
    {
        if (!services.Any(s => s.ServiceType == typeof(ActorSystem)))
        {
            var sdkAssembly = typeof(SendMessageActor).Assembly;
            var assemblies = new[] { Assembly.GetEntryAssembly() ?? Assembly.GetCallingAssembly(), sdkAssembly };

            services.AddActorSystemWithLifecycle(assemblies, config =>
            {
                config.SystemName = "MessagingActorSystem";

                configureActorSystem?.Invoke(config);
            });
        }

        services.AddTransient(provider =>
        {
            return (Func<IActorRef>)(() =>
            {
                var actorSystem = provider.GetRequiredService<ActorSystem>();
                var logger = provider.GetRequiredService<ILogger<SendMessageActor>>();
                var emailProvider = provider.GetRequiredService<IEmailProvider>();
                var smsProvider = provider.GetRequiredService<ISmsProvider>();

                return actorSystem.ActorOf(
                    SendMessageActor.Create(logger, emailProvider, smsProvider), 
                    "SendMessageActor"
                );
            });
        });
    }
}