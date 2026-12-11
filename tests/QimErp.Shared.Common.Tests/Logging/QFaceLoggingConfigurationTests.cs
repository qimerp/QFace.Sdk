using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QFace.Sdk.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace QimErp.Shared.Common.Tests.Logging;

public sealed class QFaceLoggingConfigurationTests
{
    [Fact]
    public void ConfigureLogging_RespectsLoggingLogLevelSectionIncludingDefaultOverrideAndNone()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Logs:IncludeConsole"] = "false",
                ["Logging:LogLevel:Default"] = "Warning",
                ["Logging:LogLevel:QimErp.Finance"] = "Debug",
                ["Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command"] = "None",
            })
            .Build();

        var captured = new List<LogEvent>();
        var loggerConfig = new LoggerConfiguration()
            .WriteTo.Sink(new DelegatingSink(captured.Add));

        LoggingExtensions.ConfigureLogging(configuration, loggerConfig);
        using var logger = loggerConfig.CreateLogger();

        logger.ForContext("SourceContext", "Other.Namespace").Information("should-be-dropped");
        logger.ForContext("SourceContext", "Other.Namespace").Warning("default-warning");
        logger.ForContext("SourceContext", "QimErp.Finance.Ledger").Debug("finance-debug");
        logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command").Fatal("ef-command-suppressed");

        captured.Select(e => e.RenderMessage()).Should().Contain(["default-warning", "finance-debug"]);
        captured.Select(e => e.RenderMessage()).Should().NotContain(["should-be-dropped", "ef-command-suppressed"]);
    }

    [Fact]
    public void ConfigureLogging_ReadsSerilogSectionFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Logs:IncludeConsole"] = "false",
                ["Serilog:MinimumLevel:Default"] = "Error",
                ["Serilog:MinimumLevel:Override:QimErp.Allowed"] = "Information",
            })
            .Build();

        var captured = new List<LogEvent>();
        var loggerConfig = new LoggerConfiguration()
            .WriteTo.Sink(new DelegatingSink(captured.Add));

        LoggingExtensions.ConfigureLogging(configuration, loggerConfig);
        using var logger = loggerConfig.CreateLogger();

        logger.ForContext("SourceContext", "QimErp.Blocked").Warning("blocked-warning");
        logger.ForContext("SourceContext", "QimErp.Blocked").Error("blocked-error");
        logger.ForContext("SourceContext", "QimErp.Allowed").Information("allowed-info");

        captured.Select(e => e.RenderMessage()).Should().Contain(["blocked-error", "allowed-info"]);
        captured.Select(e => e.RenderMessage()).Should().NotContain("blocked-warning");
    }

    [Fact]
    public void AddQFaceLogging_ForwardsLogsToRegisteredProvidersAndRemovesDefaultConsoleProvider()
    {
        var sink = new LogSink();
        using var host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Logs:IncludeConsole"] = "false",
                    ["Logging:LogLevel:Default"] = "Information",
                });
            })
            .ConfigureLogging(logging => logging.AddProvider(sink))
            .AddQFaceLogging()
            .Build();

        var providers = host.Services.GetServices<ILoggerProvider>().ToList();
        providers.Should().NotContain(p => p.GetType().FullName == "Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider");
        providers.Should().Contain(sink);

        var logger = host.Services.GetRequiredService<ILogger<QFaceLoggingConfigurationTests>>();
        logger.LogInformation("forwarded-to-otel-provider");

        sink.Entries.Should().Contain(e => e.Message.Contains("forwarded-to-otel-provider"));
    }

    private sealed class DelegatingSink(Action<LogEvent> emit) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => emit(logEvent);
    }
}
