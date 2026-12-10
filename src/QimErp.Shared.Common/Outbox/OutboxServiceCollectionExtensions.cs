using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.Outbox.Transports;

namespace QimErp.Shared.Common.Outbox;

public static class OutboxServiceCollectionExtensions
{
    public static IServiceCollection AddTransactionalOutbox<TContext>(
        this IServiceCollection services,
        IConfiguration? configuration = null)
        where TContext : DbContext
    {
        if (configuration is not null)
            services.Configure<OutboxOptions>(configuration.GetSection(OutboxOptions.SectionName));
        else
            services.Configure<OutboxOptions>(_ => { });

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ITransportRouting, TransportRouting>();
        services.TryAddSingleton(OutboxOrigin.FromServices);

        services.TryAddScoped<OutboxStore>(sp =>
            new OutboxStore(
                sp.GetRequiredService<TContext>(),
                sp.GetRequiredService<ILogger<OutboxStore>>(),
                sp.GetRequiredService<InProcessEventTypeCatalog>(),
                sp.GetRequiredService<OutboxOrigin>()));

        services.TryAddScoped<IOutbox>(sp =>
            new EfOutbox(
                sp.GetRequiredService<TContext>(),
                sp.GetRequiredService<ITransportRouting>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<OutboxOrigin>()));

        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IEventTransport, InProcessEventTransport>());
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IEventTransport, TemporalEventTransport>());
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IEventTransport, UnconfiguredRabbitMqTransport>());
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IEventTransport, UnconfiguredKafkaTransport>());

        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IOutboxTemporalHandler, WorkflowApprovalOutboxTemporalHandler>());

        services.TryAddSingleton<IOutboxEventTypeResolver>(sp =>
            new OutboxEventTypeResolver(sp.GetServices<OutboxEventTypeRegistration>()));
        services.TryAddSingleton(sp =>
            new InProcessEventTypeCatalog(
                sp.GetRequiredService<IOutboxEventTypeResolver>(),
                sp.GetServices<OutboxEventTypeRegistration>()));

        if (!services.Any(d => d.ImplementationType == typeof(OutboxSchemaStartupCheck<TContext>)))
            services.AddHostedService<OutboxSchemaStartupCheck<TContext>>();

        if (!services.Any(d => d.ImplementationType == typeof(OutboxRelayHostedService)))
            services.AddHostedService<OutboxRelayHostedService>();

        return services;
    }

    public static IServiceCollection AddOutboxEventType<TEvent>(this IServiceCollection services)
        where TEvent : class
    {
        services.AddSingleton(new OutboxEventTypeRegistration(typeof(TEvent).Name, typeof(TEvent)));
        return services;
    }

    public static IServiceCollection AddOutboxEventType<TEvent>(this IServiceCollection services, string eventType)
        where TEvent : class
    {
        services.AddSingleton(new OutboxEventTypeRegistration(eventType, typeof(TEvent)));
        return services;
    }
}
