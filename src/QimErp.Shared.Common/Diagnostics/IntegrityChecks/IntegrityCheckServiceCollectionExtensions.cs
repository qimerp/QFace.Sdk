using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace QimErp.Shared.Common.Diagnostics.IntegrityChecks;

/// <summary>Opt-in: AddDbContextWithOutbox calls neither helper; a module must call both to run checks.</summary>
public static class IntegrityCheckServiceCollectionExtensions
{
    public static IServiceCollection AddIntegrityCheck<TCheck>(this IServiceCollection services)
        where TCheck : class, IIntegrityCheck
    {
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IIntegrityCheck, TCheck>());
        return services;
    }

    public static IServiceCollection AddIntegrityCheckRunner(
        this IServiceCollection services, IConfiguration? configuration = null)
    {
        if (configuration != null)
            services.AddOptions<IntegrityCheckRunnerOptions>()
                .Bind(configuration.GetSection(IntegrityCheckRunnerOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
        else
            services.AddOptions<IntegrityCheckRunnerOptions>()
                .Configure(_ => { })
                .ValidateDataAnnotations()
                .ValidateOnStart();

        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IHostedService, IntegrityCheckRunnerBackgroundService>());

        return services;
    }
}
