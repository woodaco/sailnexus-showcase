using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Semantic + similarity search surface against the Python engine —
/// free-text semantic search, find-similar-by-boat-id, batch
/// similarity, and pairwise boat-vs-boat similarity. Carved off the
/// legacy ISemanticRecommendationClient god-interface during T-0688.
/// </summary>
public interface ISemanticSearchClient
{
    Task<PythonSemanticSearchResponse> SemanticSearchAsync(
        string query,
        PythonSemanticSearchFilters? filters = null,
        int maxResults = 20,
        double minSimilarity = 0.3,
        CancellationToken cancellationToken = default);

    Task<PythonSemanticSearchResponse> FindSimilarByBoatIdAsync(
        int boatId,
        string queryText,
        int maxResults = 10,
        CancellationToken cancellationToken = default);

    Task<List<PythonBatchSimilarResult>> BatchSimilarSearchAsync(
        List<PythonBatchSimilarQuery> queries,
        CancellationToken cancellationToken = default);

    Task<PythonSemanticSimilarityResponse> GetSemanticSimilarityAsync(
        int boatId1,
        int boatId2,
        string queryText1,
        string queryText2,
        CancellationToken cancellationToken = default);
}
