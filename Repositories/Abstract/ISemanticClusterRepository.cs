using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing semantic clusters
/// </summary>
public interface ISemanticClusterRepository : IGenericRepository<SemanticCluster>
{
    /// <summary>
    /// Get clusters by analysis result ID
    /// </summary>
    Task<List<SemanticCluster>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get cluster with items by cluster ID
    /// </summary>
    Task<SemanticCluster?> GetWithItemsAsync(int clusterId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Search clusters with filters
    /// </summary>
    Task<List<SemanticCluster>> SearchAsync(
        string? searchTerm = null,
        string? marketCategory = null,
        decimal? minCoherenceScore = null,
        int? minSize = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get top performing clusters
    /// </summary>
    Task<List<SemanticCluster>> GetTopClustersAsync(int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get clusters by market category
    /// </summary>
    Task<List<SemanticCluster>> GetByMarketCategoryAsync(string marketCategory, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get clusters with coherence score above threshold
    /// </summary>
    Task<List<SemanticCluster>> GetByMinCoherenceScoreAsync(decimal minCoherenceScore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get clusters by size range
    /// </summary>
    Task<List<SemanticCluster>> GetBySizeRangeAsync(int minSize, int maxSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get cluster statistics
    /// </summary>
    Task<Dictionary<string, object>> GetClusterStatisticsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Find similar clusters based on characteristics
    /// </summary>
    Task<List<SemanticCluster>> FindSimilarClustersAsync(int clusterId, int limit = 5, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get cluster distribution by market category
    /// </summary>
    Task<Dictionary<string, int>> GetClusterDistributionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete orphaned clusters without analysis results
    /// </summary>
    Task<int> DeleteOrphanedClustersAsync(CancellationToken cancellationToken = default);
}
