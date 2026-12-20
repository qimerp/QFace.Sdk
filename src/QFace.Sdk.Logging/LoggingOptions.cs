using Serilog.Events;

namespace QFace.Sdk.Logging;

public class LoggingOptions
{
    public string Url { get; set; } = "localhost";
    public string Using { get; set; } = "Graylog";
    
    public int Port { get; set; } = 12201;
    
    public string Facility { get; set; } = "QFace.Sdk.Logging";
    
    public LogEventLevel MinimumLevel { get; set; } = LogEventLevel.Information;
    
    public bool IncludeConsole { get; set; } = true;
    
    /// <summary>Udp or Http.</summary>
    public string TransportType { get; set; } = "Udp";

    /// <summary>Per-category minimum levels; configuration adds keys or replaces a default's level, it cannot remove one.</summary>
    public Dictionary<string, LogEventLevel> Overrides { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.AspNetCore"] = LogEventLevel.Warning,
        ["Microsoft.AspNetCore.Authentication"] = LogEventLevel.Information,
        ["Microsoft.AspNetCore.Authorization"] = LogEventLevel.Information,
        ["Microsoft.AspNetCore.Cors"] = LogEventLevel.Information,
        ["System.Net.Http.HttpClient"] = LogEventLevel.Warning,
        ["Polly"] = LogEventLevel.Warning,
    };

    /// <summary>Below-Warning events for these request paths (and their child paths) are dropped; configuration appends to the defaults.</summary>
    public string[] HealthCheckPaths { get; set; } = { "/ready", "/live", "/alive", "/health" };
}