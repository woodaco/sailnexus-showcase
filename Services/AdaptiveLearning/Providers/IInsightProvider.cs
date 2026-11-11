using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers;

/// <summary>Analogous to <see cref="IRecommendationProvider"/>, for the Insights tab.</summary>
public interface IInsightProvider
{
    string ProviderKey { get; }

    IAsyncEnumerable<LearningInsightCardDto> GenerateAsync(
        ProviderContext ctx, CancellationToken cancellationToken);
}
