using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Recommendation-engine surface against the Python semantic service —
/// personalised + taste-based recommendations + the collaborative-
/// filtering matrix rebuild trigger and stats read. Carved off the
/// legacy ISemanticRecommendationClient god-interface during T-0688.
/// </summary>
public interface ISemanticRecommendationsClient
{
    Task<PythonSemanticRecommendationsResponse> GetSemanticRecommendationsAsync(
        string userId,
        PythonSemanticRecommendationsRequest request,
        CancellationToken cancellationToken = default);

    Task<PythonSemanticRecommendationsResponse> GetTasteBasedRecommendationsAsync(
        string userId,
        List<int> favoriteBoatIds,
        int maxRecommendations = 20,
        CancellationToken cancellationToken = default);

    Task<bool> TriggerCollaborativeFilteringRebuildAsync(
        int daysBack = 7,
        bool forceSync = true,
        CancellationToken cancellationToken = default);

    Task<CollaborativeFilteringStats?> GetCollaborativeFilteringStatsAsync(
        CancellationToken cancellationToken = default);
}
