using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.Graylog;
using Serilog.Sinks.Graylog.Core.Transport;

namespace QFace.Sdk.Logging;

public static class LoggingExtensions
    {
        private const string ConsoleLoggerProviderTypeName = "Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider";
        private const LogEventLevel SuppressedLevel = (LogEventLevel)(1 + (int)LogEventLevel.Fatal);

        public static IHostBuilder AddQFaceLogging(this IHostBuilder hostBuilder)
        {
            return hostBuilder
                .ConfigureServices((_, services) =>
                {
                    // Remove default MEL Console provider so writeToProviders: true feeds OpenTelemetry without duplicate stdout lines.
                    for (var i = services.Count - 1; i >= 0; i--)
                    {
                        var descriptor = services[i];
                        var implTypeName = descriptor.ImplementationType?.FullName ?? descriptor.ImplementationInstance?.GetType().FullName;
                        if (descriptor.ServiceType == typeof(ILoggerProvider) && implTypeName == ConsoleLoggerProviderTypeName)
                        {
                            services.RemoveAt(i);
                        }
                    }
                })
                .UseSerilog((context, loggerConfig) =>
                {
                    ConfigureLogging(context.Configuration, loggerConfig);
                }, writeToProviders: true);
        }

        public static void ConfigureQFaceLogging(this IConfiguration configuration)
        {
            var loggerConfig = new LoggerConfiguration();
            ConfigureLogging(configuration, loggerConfig);
            Log.Logger = loggerConfig.CreateLogger();
        }

        internal static void ConfigureLogging(IConfiguration configuration, LoggerConfiguration loggerConfig)
        {
            try
            {
                var opts = new LoggingOptions();
                configuration.GetSection("Logs").Bind(opts);

                if (!opts.Using.Equals("Graylog", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Unsupported logging sink: {opts.Using}");
                }

                var transportType = opts.TransportType?.Equals("Http", StringComparison.OrdinalIgnoreCase) == true
                    ? TransportType.Http
                    : TransportType.Udp;

                loggerConfig.MinimumLevel.Is(opts.MinimumLevel);
                foreach (var (category, level) in opts.Overrides)
                    loggerConfig.MinimumLevel.Override(category, level);

                ApplyLoggingLogLevelSection(configuration, loggerConfig);
                loggerConfig.ReadFrom.Configuration(configuration);

                loggerConfig
                    .Filter.ByExcluding(e => IsHealthCheckNoise(e, opts.HealthCheckPaths))
                    .Enrich.FromLogContext();

                if (opts.IncludeConsole)
                {
                    loggerConfig.WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}");
                }

                loggerConfig.WriteTo.Graylog(new GraylogSinkOptions
                {
                    HostnameOrAddress = opts.Url,
                    Port = opts.Port,
                    Facility = opts.Facility,
                    Host = Environment.MachineName,
                    TransportType = transportType,
                    MinimumLogEventLevel = LevelAlias.Minimum,
                });
            }
            catch (Exception ex)
            {
                loggerConfig
                    .MinimumLevel.Information()
                    .WriteTo.Console(outputTemplate:
                        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} (Fallback){NewLine}{Exception}");

                Console.Error.WriteLine($"Error configuring QFace logging: {ex.Message}");
            }
        }

        private static void ApplyLoggingLogLevelSection(IConfiguration configuration, LoggerConfiguration loggerConfig)
        {
            var logLevelSection = configuration.GetSection("Logging:LogLevel");
            if (!logLevelSection.Exists())
                return;

            foreach (var child in logLevelSection.GetChildren())
            {
                if (string.IsNullOrWhiteSpace(child.Value) || !TryMapLogLevel(child.Value, out var serilogLevel))
                    continue;

                if (child.Key.Equals("Default", StringComparison.OrdinalIgnoreCase))
                    loggerConfig.MinimumLevel.Is(serilogLevel);
                else
                    loggerConfig.MinimumLevel.Override(child.Key, serilogLevel);
            }
        }

        private static bool TryMapLogLevel(string value, out LogEventLevel level)
        {
            if (Enum.TryParse<LogLevel>(value, ignoreCase: true, out var melLevel))
            {
                level = melLevel switch
                {
                    LogLevel.Trace => LogEventLevel.Verbose,
                    LogLevel.Debug => LogEventLevel.Debug,
                    LogLevel.Information => LogEventLevel.Information,
                    LogLevel.Warning => LogEventLevel.Warning,
                    LogLevel.Error => LogEventLevel.Error,
                    LogLevel.Critical => LogEventLevel.Fatal,
                    LogLevel.None => SuppressedLevel,
                    _ => LogEventLevel.Information,
                };
                return true;
            }

            return Enum.TryParse(value, ignoreCase: true, out level);
        }

        private static readonly string[] RequestPathProperties = { "RequestPath", "Path", "PathAndQuery" };

        internal static bool IsHealthCheckNoise(LogEvent logEvent, IReadOnlyCollection<string> healthCheckPaths)
        {
            if (logEvent.Level >= LogEventLevel.Warning || healthCheckPaths.Count == 0)
                return false;

            foreach (var name in RequestPathProperties)
            {
                if (logEvent.Properties.TryGetValue(name, out var value)
                    && value is ScalarValue { Value: string path }
                    && healthCheckPaths.Any(p => IsSameOrChildPath(path, p)))
                    return true;
            }

            return false;
        }

        private static bool IsSameOrChildPath(string path, string root) =>
            !string.IsNullOrWhiteSpace(root)
            && path.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            && (path.Length == root.Length || path[root.Length] is '/' or '?');
    }
