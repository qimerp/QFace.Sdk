namespace QFace.Sdk.AI.Services;

public interface IForecastingService
{
    /// <summary>A null method falls back to request.Method, then AIOptions.DefaultForecastMethod.</summary>
    Task<ForecastResult> CalculateForecastAsync(ForecastRequest request, ForecastMethod? method = null, CancellationToken cancellationToken = default);
    
    Task<List<ForecastResult>> CalculateMultipleForecastsAsync(List<ForecastRequest> requests, CancellationToken cancellationToken = default);
}

