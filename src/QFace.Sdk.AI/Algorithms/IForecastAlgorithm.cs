namespace QFace.Sdk.AI.Algorithms;

public interface IForecastAlgorithm
{
    string AlgorithmName { get; }
    
    Task<ForecastResult> CalculateForecastAsync(ForecastRequest request, ForecastMethod method, CancellationToken cancellationToken = default);
}

