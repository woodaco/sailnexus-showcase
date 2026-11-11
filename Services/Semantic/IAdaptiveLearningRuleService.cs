using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// CRUD + reads on <see cref="AdaptiveLearningRule"/>. Rules belong to a
/// learning-result session (FK), but the rule lifecycle is independent
/// of the session (rules outlive sessions, get reactivated, etc.) — so
/// the surface is its own narrow interface.
/// </summary>
public interface IAdaptiveLearningRuleService
{
    Task<List<AdaptiveLearningRuleDto>> GetLearningRulesAsync(int learningResultId);
    Task<List<AdaptiveLearningRuleDto>> GetActiveLearningRulesAsync();
    Task<AdaptiveLearningRuleDto?> GetAdaptiveLearningRuleAsync(int ruleId);
    Task<bool> UpdateLearningRuleAsync(UpdateLearningRuleRequest request);
    Task<AdaptiveLearningRuleDto> CreateAdaptiveLearningRuleAsync(AdaptiveLearningRule rule);
    Task<bool> UpdateAdaptiveLearningRuleAsync(AdaptiveLearningRule rule);
}
