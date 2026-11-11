using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing semantic cluster items
/// </summary>
public interface ISemanticClusterItemRepository : IGenericRepository<SemanticClusterItem>
{
    /// <summary>
    /// Get cluster items by cluster ID
    /// </summary>
    Task<List<SemanticClusterItem>> GetByClusterAsync(int clusterId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get cluster items by content hash
    /// </summary>
    Task<List<SemanticClusterItem>> GetByContentHashAsync(string contentHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get cluster items by similarity score range
    /// </summary>
    Task<List<SemanticClusterItem>> GetBySimilarityScoreRangeAsync(decimal minScore, decimal maxScore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Find similar items to a given item
    /// </summary>
    Task<List<SemanticClusterItem>> FindSimilarItemsAsync(int itemId, int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get items with highest similarity scores in a cluster
    /// </summary>
    Task<List<SemanticClusterItem>> GetTopSimilarItemsAsync(int clusterId, int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get cluster item statistics
    /// </summary>
    Task<Dictionary<string, object>> GetItemStatisticsAsync(int clusterId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete items with low similarity scores
    /// </summary>
    Task<int> DeleteLowSimilarityItemsAsync(decimal minScore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get items by extracted data field
    /// </summary>
    Task<List<SemanticClusterItem>> SearchByExtractedDataAsync(string fieldName, string fieldValue, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get item count by cluster
    /// </summary>
    Task<Dictionary<int, int>> GetItemCountByClusterAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete orphaned items without clusters
    /// </summary>
    Task<int> DeleteOrphanedItemsAsync(CancellationToken cancellationToken = default);
}
