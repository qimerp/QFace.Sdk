namespace QFace.Sdk.AI.Services;

public interface ISkillsAnalysisService
{
    Task<SkillsGapResult> AnalyzeSkillsGapAsync(SkillsGapRequest request, CancellationToken cancellationToken = default);
    
    Task<List<SkillsRecommendation>> GenerateRecommendationsAsync(SkillsGapResult gapAnalysis, CancellationToken cancellationToken = default);
}

