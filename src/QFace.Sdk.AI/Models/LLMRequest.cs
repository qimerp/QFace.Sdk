namespace QFace.Sdk.AI.Models;

public class LLMRequest
{
    public string Prompt { get; set; } = string.Empty;
    
    public string? Provider { get; set; }
    
    public string? Model { get; set; }
    
    public int? MaxTokens { get; set; }
    
    public double? Temperature { get; set; }
    
    public Dictionary<string, object>? Parameters { get; set; }
    
    public List<LLMMessage>? Messages { get; set; }
}

public class LLMMessage
{
    /// <summary>system, user or assistant.</summary>
    public string Role { get; set; } = string.Empty;
    
    public string Content { get; set; } = string.Empty;
}

public class LLMResponse
{
    public string Content { get; set; } = string.Empty;
    
    public string Provider { get; set; } = string.Empty;
    
    public string Model { get; set; } = string.Empty;
    
    public int TokensUsed { get; set; }
    
    public Dictionary<string, object>? Metadata { get; set; }
}

