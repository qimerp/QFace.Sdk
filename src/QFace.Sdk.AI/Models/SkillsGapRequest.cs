namespace QFace.Sdk.AI.Models;

public class SkillsGapRequest
{
    public List<string> RequiredSkills { get; set; } = new();
    
    public List<string> CurrentSkills { get; set; } = new();
    
    public bool UseLLMForAnalysis { get; set; } = false;
    
    public string? LLMProvider { get; set; }
}

public class SkillsGapResult
{
    public List<string> GapSkills { get; set; } = new();
    
    public List<string> MatchedSkills { get; set; } = new();
    
    /// <summary>Values are Critical, High, Medium or Low.</summary>
    public Dictionary<string, string> GapSeverity { get; set; } = new();
    
    public List<SkillsRecommendation> Recommendations { get; set; } = new();
    
    public Dictionary<string, object>? Metadata { get; set; }
}

public class SkillsRecommendation
{
    public string Skill { get; set; } = string.Empty;
    
    /// <summary>Training, Hiring or External.</summary>
    public string RecommendationType { get; set; } = string.Empty;
    
    public string Description { get; set; } = string.Empty;
    
    /// <summary>Critical, High, Medium or Low.</summary>
    public string Priority { get; set; } = string.Empty;
}

