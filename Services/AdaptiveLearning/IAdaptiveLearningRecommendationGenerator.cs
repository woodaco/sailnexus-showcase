using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning;

public interface IAdaptiveLearningRecommendationGenerator
{
    Task<List<LearningRecommendationCardDto>> GenerateAsync(
        string aspNetUserId, CancellationToken cancellationToken = default);
}

public interface IAdaptiveLearningInsightGenerator
{
    Task<List<LearningInsightCardDto>> GenerateAsync(
        string aspNetUserId, CancellationToken cancellationToken = default);
}
