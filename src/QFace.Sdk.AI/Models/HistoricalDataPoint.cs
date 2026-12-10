namespace QFace.Sdk.AI.Models;

public class HistoricalDataPoint
{
    public DateTime Date { get; set; }
    
    public decimal Value { get; set; }
    
    public Dictionary<string, object>? Metadata { get; set; }
}

