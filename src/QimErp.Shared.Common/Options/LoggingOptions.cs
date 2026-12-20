using Serilog.Events;

namespace QimErp.Shared.Common.Options;

public class LoggingOptions
{
    public string Url { get; set; } = "localhost";
    
    public string Using { get; set; } = "Graylog";
    
    public int Port { get; set; } = 12201;
    
    public string Facility { get; set; } = "QimErp";
    
    public LogEventLevel MinimumLevel { get; set; } = LogEventLevel.Information;
    
    public bool IncludeConsole { get; set; } = true;
    
    public string TransportType { get; set; } = "Udp";
}


