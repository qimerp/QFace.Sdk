using Microsoft.Extensions.DependencyInjection.Extensions;

namespace QFace.Sdk.AI.Extensions;

public static class AIExtensions
{
    public static IServiceCollection AddAIServices(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = "AI")
    {
        services.Configure<AIOptions>(configuration.GetSection(sectionName));

        // TryAdd: Shared.Common's cache-backed provider must be able to replace this.
        services.TryAddSingleton<IAIOptionsProvider, LocalAIOptionsProvider>();

        services.AddSingleton<HttpClient>();

        services.AddSingleton<ILLMProvider, OpenAIProvider>();
        services.AddSingleton<ILLMProvider, OllamaProvider>();
        services.AddSingleton<ILLMProvider, AnthropicProvider>();
        services.AddSingleton<ILLMProvider, GoogleGeminiProvider>();
        services.AddSingleton<ILLMProvider, DeepSeekProvider>();
        services.AddSingleton<LLMProviderFactory>();

        services.AddSingleton<IEmbeddingProvider, GoogleGeminiEmbeddingProvider>();
        services.AddSingleton<EmbeddingProviderFactory>();
        
        services.AddSingleton<IForecastAlgorithm, TrendAnalysisAlgorithm>();
        services.AddSingleton<IForecastAlgorithm, RegressionAnalysisAlgorithm>();
        services.AddSingleton<IForecastAlgorithm, ManualForecastAlgorithm>();
        
        var aiOptions = configuration.GetSection(sectionName).Get<AIOptions>();
        if (aiOptions?.EnableMLForecasting == true)
        {
            services.AddSingleton<IForecastAlgorithm, MLForecastAlgorithm>();
        }
        
        services.AddScoped<IForecastingService, ForecastingService>();
        services.AddScoped<ISkillsAnalysisService, SkillsAnalysisService>();
        services.AddScoped<ILLMService, LLMService>();
        services.AddScoped<IEmbeddingService, EmbeddingService>();
        
        return services;
    }
}

