using Microsoft.Extensions.Http;
using QimErp.Shared.Common.Notifications.Providers;

namespace QimErp.Shared.Common.Notifications.Extensions;

public static class NotificationChannelServiceCollectionExtensions
{
    public static IServiceCollection AddNotificationChannelProviders(this IServiceCollection services)
    {
        ConfigureHardenedOutboundClient(services, nameof(WebhookBasedNotificationProvider));
        ConfigureHardenedOutboundClient(services, nameof(SmsNotificationProvider));

        services.AddScoped<INotificationChannelProvider, SlackNotificationProvider>();
        services.AddScoped<INotificationChannelProvider, TeamsNotificationProvider>();
        services.AddScoped<INotificationChannelProvider, DiscordNotificationProvider>();
        services.AddScoped<INotificationChannelProvider, SmsNotificationProvider>();
        services.AddScoped<INotificationChannelProvider, GoogleMeetConferencingProvider>();
        services.AddScoped<INotificationChannelProvider, ZoomConferencingProvider>();
        services.AddScoped<INotificationChannelProvider, TeamsMeetingConferencingProvider>();
        services.AddScoped<INotificationChannelProvider, WebhookNotificationProvider>();

        services.AddScoped<INotificationDispatcher, NotificationDispatcher>();

        return services;
    }

    private static void ConfigureHardenedOutboundClient(IServiceCollection services, string clientName)
    {
        services.AddHttpClient(clientName, client =>
        {
            client.Timeout = OutboundWebhookUrlValidator.DefaultRequestTimeout;
        });

        // PostConfigure runs after ConfigureHttpClientDefaults; clearing builder actions prevents
        // AddServiceDiscovery() and AddStandardResilienceHandler() from rewriting outbound URLs
        // or retrying non-idempotent POST/paid SMS requests.
        services.PostConfigure<HttpClientFactoryOptions>(clientName, options =>
        {
            options.HttpClientActions.Clear();
            options.HttpClientActions.Add(client =>
            {
                client.Timeout = OutboundWebhookUrlValidator.DefaultRequestTimeout;
            });

            options.HttpMessageHandlerBuilderActions.Clear();
            options.HttpMessageHandlerBuilderActions.Add(builder =>
            {
                builder.AdditionalHandlers.Clear();
                builder.PrimaryHandler = OutboundWebhookUrlValidator.CreateHardenedSocketsHttpHandler();
            });
        });
    }
}
