namespace QFace.Sdk.AI.Models;

public class AIOptions
{
    [System.Text.Json.Serialization.JsonIgnore]
    internal bool TenantProviderBound { get; private set; }

    /// <summary>Throws InvalidOperationException when the selected provider has no API key; clears every other provider's settings.</summary>
    public AIOptions BindToTenantProvider()
    {
        var selection = DefaultLLMProvider?.ToUpperInvariant();
        var key = selection switch
        {
            "OPENAI" or "OLLAMA" => OpenAI.ApiKey,
            "ANTHROPIC" => Anthropic.ApiKey,
            "GOOGLEGEMINI" => GoogleGemini.ApiKey,
            "DEEPSEEK" => DeepSeek.ApiKey,
            _ => null
        };
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("The selected workspace AI provider is unavailable.");

        var result = (AIOptions)MemberwiseClone();
        result.TenantProviderBound = true;
        if (selection is not ("OPENAI" or "OLLAMA"))
            result.OpenAI = new OpenAIOptions();
        if (selection != "ANTHROPIC")
            result.Anthropic = new AnthropicOptions();
        if (selection != "GOOGLEGEMINI")
            result.GoogleGemini = new GoogleGeminiOptions();
        if (selection != "DEEPSEEK")
            result.DeepSeek = new DeepSeekOptions();
        return result;
    }

    internal string? TenantModel => DefaultLLMProvider?.ToUpperInvariant() switch
    {
        "OPENAI" or "OLLAMA" => OpenAI.DefaultModel,
        "ANTHROPIC" => Anthropic.DefaultModel,
        "GOOGLEGEMINI" => GoogleGemini.DefaultModel,
        "DEEPSEEK" => DeepSeek.DefaultModel,
        _ => null
    };

    public string DefaultLLMProvider { get; set; } = "OpenAI";

    public string DefaultEmbeddingProvider { get; set; } = "GoogleGemini";
    
    public OpenAIOptions OpenAI { get; set; } = new();
    
    public AnthropicOptions Anthropic { get; set; } = new();
    
    public GoogleGeminiOptions GoogleGemini { get; set; } = new();

    public DeepSeekOptions DeepSeek { get; set; } = new();

    public ForecastMethod DefaultForecastMethod { get; set; } = ForecastMethod.Regression;
    
    public bool EnableMLForecasting { get; set; } = false;
    
    public string MLModelPath { get; set; } = "./ml-models";
}

public class OpenAIOptions
{
    public string ApiKey { get; set; } = string.Empty;
    
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
    
    public string DefaultModel { get; set; } = "gpt-4";
    
    public int MaxTokens { get; set; } = 2000;
    
    /// <summary>0.0 to 2.0.</summary>
    public double Temperature { get; set; } = 0.7;
}

public class AnthropicOptions
{
    public string ApiKey { get; set; } = string.Empty;
    
    public string BaseUrl { get; set; } = "https://api.anthropic.com/v1";
    
    public string DefaultModel { get; set; } = "claude-sonnet-4-20250514";
    
    public string ApiVersion { get; set; } = "2023-06-01";
    
    public int MaxTokens { get; set; } = 4096;

    /// <summary>0.0 to 1.0.</summary>
    public double Temperature { get; set; } = 0.7;
}

public class DeepSeekOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.deepseek.com/v1";

    public string DefaultModel { get; set; } = "deepseek-chat";

    public int MaxTokens { get; set; } = 2000;

    /// <summary>0.0 to 2.0.</summary>
    public double Temperature { get; set; } = 0.7;
}

public class GoogleGeminiOptions
{
    public string ApiKey { get; set; } = string.Empty;
    
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1";
    
    public string DefaultModel { get; set; } = "gemini-pro";

    public string DefaultEmbeddingModel { get; set; } = "text-embedding-004";
    
    public int MaxTokens { get; set; } = 2000;
}

