namespace QFace.Sdk.AI.Models;

public class ForecastRequest
{
    public List<HistoricalDataPoint> HistoricalData { get; set; } = new();
    
    public DateTime TargetDate { get; set; }
    
    public ForecastMethod Method { get; set; } = ForecastMethod.Regression;
    
    public Dictionary<string, object>? Assumptions { get; set; }
    
    /// <summary>0-100.</summary>
    public int? ConfidenceLevel { get; set; }
}

public class ForecastResult
{
    public decimal ForecastedValue { get; set; }
    
    public DateTime TargetDate { get; set; }
    
    public ForecastMethod Method { get; set; } = ForecastMethod.Regression;
    
    /// <summary>0-100.</summary>
    public int ConfidenceLevel { get; set; }
    
    public decimal? LowerBound { get; set; }
    
    public decimal? UpperBound { get; set; }
    
    public Dictionary<string, object>? Metadata { get; set; }
    
    public List<string>? Warnings { get; set; }
}

