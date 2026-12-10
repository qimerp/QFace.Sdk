using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Temporalio.Client;
using Temporalio.Extensions.Hosting;
using QFace.Sdk.Temporal.Abstractions;
using QFace.Sdk.Temporal.HealthChecks;
using QFace.Sdk.Temporal.Helpers;
using QFace.Sdk.Temporal.Implementations;
using QFace.Sdk.Temporal.Interceptors;
using QFace.Sdk.Temporal.Options;

namespace QFace.Sdk.Temporal.Extensions;

public static class TemporalClientServiceCollectionExtensions
{
    /// <summary>Host refuses to start if Address is empty; safe to call more than once (TryAdd).</summary>
    public static IServiceCollection AddTemporalClient(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<TemporalOptions>()
            .Bind(configuration.GetSection(TemporalOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.RegisterTemporalClient(sp =>
        {
            var opts = configuration
                .GetSection(TemporalOptions.SectionName)
                .Get<TemporalOptions>() ?? new TemporalOptions();
            return opts;
        });
    }

    public static IServiceCollection AddTemporalClient(
        this IServiceCollection services,
        Action<TemporalOptions> configure)
    {
        var opts = new TemporalOptions();
        configure(opts);

        services.AddOptions<TemporalOptions>()
            .Configure(configure)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.RegisterTemporalClient(_ => opts);
    }


    private static IServiceCollection RegisterTemporalClient(
        this IServiceCollection services,
        Func<IServiceProvider, TemporalOptions> optionsFactory)
    {
        services.TryAddSingleton<ITemporalClient>(sp =>
        {
            var opts   = optionsFactory(sp);
            var logger = sp.GetRequiredService<ILogger<ITemporalClient>>();

            var connectOptions = BuildConnectOptions(opts, logger);
            connectOptions.Interceptors = [new AmbientTenantHeaderClientInterceptor(sp.GetService<IAmbientTenantAccessor>())];
            return TemporalClient.ConnectAsync(connectOptions).GetAwaiter().GetResult();
        });

        services.TryAddSingleton<IWorkflowStarter,     WorkflowStarter>();
        services.TryAddSingleton<IWorkflowSignaller,   WorkflowSignaller>();
        services.TryAddSingleton<IWorkflowQueryClient, WorkflowQueryClient>();
        services.TryAddSingleton<IWorkflowTerminator,  WorkflowTerminator>();

        services.AddOptions<HostOptions>()
            .Configure<IOptions<TemporalOptions>>((hostOpts, temporalOpts) =>
            {
                var behavior = temporalOpts.Value.WorkerFailureBehavior;
                hostOpts.BackgroundServiceExceptionBehavior = behavior == WorkerFailureBehavior.ContinueWithUnhealthy
                    ? BackgroundServiceExceptionBehavior.Ignore
                    : BackgroundServiceExceptionBehavior.StopHost;
            });

        return services;
    }

    internal static TemporalClientConnectOptions BuildConnectOptions(TemporalOptions opts, ILogger logger)
    {
        var address = (opts.Address ?? Environment.GetEnvironmentVariable("TEMPORAL_ADDRESS") ?? "localhost:7233").Trim();
        var @namespace = (opts.Namespace ?? Environment.GetEnvironmentVariable("TEMPORAL_NAMESPACE") ?? "default").Trim();
        var apiKey = !string.IsNullOrWhiteSpace(opts.ApiKey)
            ? opts.ApiKey.Trim()
            : Environment.GetEnvironmentVariable("TEMPORAL_API_KEY")?.Trim();

        var useTls = opts.EnableTls
            ?? (!string.IsNullOrEmpty(apiKey) || !TemporalNaming.IsLocalAddress(address));

        logger.LogInformation(
            "Connecting. Address={Address}, Namespace={Namespace}, TLS={UseTls}, ApiKey={HasApiKey}",
            address, @namespace, useTls, !string.IsNullOrEmpty(apiKey));

        var connectOptions = new TemporalClientConnectOptions
        {
            TargetHost = address,
            Namespace  = @namespace
        };

        if (!string.IsNullOrEmpty(apiKey))
        {
            if (useTls)
            {
                connectOptions.ApiKey = apiKey;
            }
            else
            {
                connectOptions.RpcMetadata = new Dictionary<string, string>
                {
                    ["authorization"] = $"Bearer {apiKey}"
                };
            }
        }

        if (useTls)
        {
            var tlsOptions = new TlsOptions();

            if (opts.Tls != null)
            {
                if (!string.IsNullOrWhiteSpace(opts.Tls.ServerRootCaCert))
                    tlsOptions.ServerRootCACert =
                        System.Text.Encoding.UTF8.GetBytes(opts.Tls.ServerRootCaCert);

                tlsOptions.Domain = !string.IsNullOrWhiteSpace(opts.Tls.Domain)
                    ? opts.Tls.Domain
                    : TemporalNaming.ExtractHost(address);

                if (!string.IsNullOrWhiteSpace(opts.Tls.ClientCert) &&
                    !string.IsNullOrWhiteSpace(opts.Tls.ClientPrivateKey))
                {
                    tlsOptions.ClientCert =
                        System.Text.Encoding.UTF8.GetBytes(opts.Tls.ClientCert);
                    tlsOptions.ClientPrivateKey =
                        System.Text.Encoding.UTF8.GetBytes(opts.Tls.ClientPrivateKey);
                }
            }
            else
            {
                tlsOptions.Domain = TemporalNaming.ExtractHost(address);
            }

            connectOptions.Tls = tlsOptions;
        }

        return connectOptions;
    }
}
