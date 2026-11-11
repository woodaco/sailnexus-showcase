using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Complete Entity Framework Core implementation for semantic cluster item repository
/// Provides data access for semantic intelligence clustering operations
/// </summary>
public class SemanticClusterItemRepository : GenericRepository<SemanticClusterItem>, ISemanticClusterItemRepository
{
    private new readonly SailboatNexusContext _context;
    private readonly ILogger<SemanticClusterItemRepository> _logger;

    public SemanticClusterItemRepository(
        SailboatNexusContext context,
        ILogger<SemanticClusterItemRepository> logger) : base(context)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<SemanticClusterItem>> GetByClusterAsync(int clusterId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching cluster items for cluster ID: {ClusterId}", clusterId);

            var items = await _context.SemanticClusterItems
                .AsNoTracking()
                .Include(sci => sci.SemanticCluster)
                .Include(sci => sci.BoatListing)
                    .ThenInclude(bl => bl.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1))
                .Where(sci => sci.SemanticClusterId == clusterId)
                .OrderByDescending(sci => sci.SimilarityScore)
                .ThenBy(sci => sci.CreatedAt)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} cluster items for cluster {ClusterId}", items.Count, clusterId);
            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching cluster items for cluster {ClusterId}", clusterId);
            throw;
        }
    }

    public async Task<List<SemanticClusterItem>> GetByContentHashAsync(string contentHash, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(contentHash))
            {
                throw new ArgumentException("Content hash cannot be null or empty", nameof(contentHash));
            }

            _logger.LogDebug("Fetching cluster items by content hash: {ContentHash}", contentHash);

            var items = await _context.SemanticClusterItems
                .AsNoTracking()
                .Include(sci => sci.SemanticCluster)
                .Include(sci => sci.BoatListing)
                .Where(sci => sci.ContentHash == contentHash)
                .OrderByDescending(sci => sci.SimilarityScore)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} cluster items for content hash {ContentHash}", items.Count, contentHash);
            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching cluster items for content hash {ContentHash}", contentHash);
            throw;
        }
    }

    public async Task<List<SemanticClusterItem>> GetBySimilarityScoreRangeAsync(decimal minScore, decimal maxScore, CancellationToken cancellationToken = default)
    {
        try
        {
            if (minScore > maxScore)
            {
                throw new ArgumentException("Minimum score cannot be greater than maximum score");
            }

            _logger.LogDebug("Fetching cluster items with similarity score between {MinScore} and {MaxScore}",
                minScore, maxScore);

            var items = await _context.SemanticClusterItems
                .AsNoTracking()
                .Include(sci => sci.SemanticCluster)
                .Include(sci => sci.BoatListing)
                .Where(sci => sci.SimilarityScore >= minScore && sci.SimilarityScore <= maxScore)
                .OrderByDescending(sci => sci.SimilarityScore)
                .ThenBy(sci => sci.SemanticClusterId)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} cluster items with similarity score between {MinScore} and {MaxScore}",
                items.Count, minScore, maxScore);
            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching cluster items by similarity score range {MinScore}-{MaxScore}",
                minScore, maxScore);
            throw;
        }
    }

    public async Task<List<SemanticClusterItem>> FindSimilarItemsAsync(int itemId, int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Finding similar items for item {ItemId}, limit: {Limit}", itemId, limit);

            // Get the source item to find similar items
            var sourceItem = await _context.SemanticClusterItems
                .AsNoTracking()
                .Include(sci => sci.SemanticCluster)
                .FirstOrDefaultAsync(sci => sci.Id == itemId, cancellationToken);

            if (sourceItem == null)
            {
                _logger.LogWarning("Source item {ItemId} not found for similarity search", itemId);
                return new List<SemanticClusterItem>();
            }

            // Find similar items using multiple criteria
            var similarItems = await _context.SemanticClusterItems
                .AsNoTracking()
                .Include(sci => sci.SemanticCluster)
                .Include(sci => sci.BoatListing)
                    .ThenInclude(bl => bl.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1))
                .Where(sci => sci.Id != itemId) // Exclude the source item
                .Where(sci =>
                    // Same cluster with high similarity
                    (sci.SemanticClusterId == sourceItem.SemanticClusterId && sci.SimilarityScore >= 0.7m) ||
                    // Different cluster but very high similarity and similar content characteristics
                    (sci.SemanticClusterId != sourceItem.SemanticClusterId &&
                     sci.SimilarityScore >= 0.8m &&
                     sci.ContentHash != null && sourceItem.ContentHash != null &&
                     sci.ContentHash.Substring(0, Math.Min(8, sci.ContentHash.Length)) ==
                     sourceItem.ContentHash.Substring(0, Math.Min(8, sourceItem.ContentHash.Length)))
                )
                .OrderByDescending(sci => sci.SimilarityScore)
                .ThenByDescending(sci => sci.SemanticClusterId == sourceItem.SemanticClusterId ? 1 : 0) // Prioritize same cluster
                .Take(limit)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Found {Count} similar items for item {ItemId}", similarItems.Count, itemId);
            return similarItems;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding similar items for item {ItemId}", itemId);
            throw;
        }
    }

    public async Task<List<SemanticClusterItem>> GetTopSimilarItemsAsync(int clusterId, int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching top {Limit} similar items from cluster {ClusterId}", limit, clusterId);

            var items = await _context.SemanticClusterItems
                .AsNoTracking()
                .Include(sci => sci.SemanticCluster)
                .Include(sci => sci.BoatListing)
                    .ThenInclude(bl => bl.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1))
                .Where(sci => sci.SemanticClusterId == clusterId)
                .OrderByDescending(sci => sci.SimilarityScore)
                .ThenByDescending(sci => sci.CreatedAt)
                .Take(limit)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} top similar items from cluster {ClusterId}", items.Count, clusterId);
            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching top similar items from cluster {ClusterId}", clusterId);
            throw;
        }
    }

    public async Task<Dictionary<string, object>> GetItemStatisticsAsync(int clusterId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Calculating statistics for cluster {ClusterId}", clusterId);

            var clusterItems = await _context.SemanticClusterItems
                .AsNoTracking()
                .Where(sci => sci.SemanticClusterId == clusterId)
                .ToListAsync(cancellationToken);

            if (!clusterItems.Any())
            {
                return new Dictionary<string, object>
                {
                    ["total_items"] = 0,
                    ["average_similarity"] = 0m,
                    ["min_similarity"] = 0m,
                    ["max_similarity"] = 0m,
                    ["similarity_std_dev"] = 0m
                };
            }

            var similarityScores = clusterItems.Select(ci => ci.SimilarityScore).ToList();
            var averageSimilarity = similarityScores.Average();
            var minSimilarity = similarityScores.Min();
            var maxSimilarity = similarityScores.Max();

            // Calculate standard deviation
            var variance = similarityScores.Average(score => Math.Pow((double)(score - averageSimilarity), 2));
            var standardDeviation = (decimal)Math.Sqrt(variance);

            // Additional statistics
            var itemsByContentType = clusterItems
                .GroupBy(ci => GetContentTypeFromExtractedData(ci.ExtractedData))
                .ToDictionary(g => g.Key, g => g.Count());

            var qualityScores = clusterItems
                .Select(ci => ci.QualityScore)
                .ToList();

            var statistics = new Dictionary<string, object>
            {
                ["cluster_id"] = clusterId,
                ["total_items"] = clusterItems.Count,
                ["average_similarity"] = Math.Round(averageSimilarity, 4),
                ["min_similarity"] = minSimilarity,
                ["max_similarity"] = maxSimilarity,
                ["similarity_std_dev"] = Math.Round(standardDeviation, 4),
                ["items_by_content_type"] = itemsByContentType,
                ["high_similarity_items"] = clusterItems.Count(ci => ci.SimilarityScore >= 0.8m),
                ["medium_similarity_items"] = clusterItems.Count(ci => ci.SimilarityScore >= 0.6m && ci.SimilarityScore < 0.8m),
                ["low_similarity_items"] = clusterItems.Count(ci => ci.SimilarityScore < 0.6m),
                ["items_with_quality_score"] = qualityScores.Count,
                ["average_quality_score"] = qualityScores.Any() ? Math.Round(qualityScores.Average(), 4) : (decimal?)null,
                ["created_date_range"] = new
                {
                    earliest = clusterItems.Min(ci => ci.CreatedAt),
                    latest = clusterItems.Max(ci => ci.CreatedAt)
                },
                ["unique_content_hashes"] = clusterItems.Where(ci => !string.IsNullOrEmpty(ci.ContentHash))
                    .Select(ci => ci.ContentHash).Distinct().Count()
            };

            _logger.LogDebug("Calculated statistics for cluster {ClusterId}: {TotalItems} items",
                clusterId, clusterItems.Count);

            return statistics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating statistics for cluster {ClusterId}", clusterId);
            throw;
        }
    }

    public async Task<int> DeleteLowSimilarityItemsAsync(decimal minScore, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Deleting cluster items with similarity score below {MinScore}", minScore);

            // Get items to delete for logging purposes
            var itemsToDelete = await _context.SemanticClusterItems
                .Where(sci => sci.SimilarityScore < minScore)
                .CountAsync(cancellationToken);

            if (itemsToDelete == 0)
            {
                _logger.LogInformation("No items found with similarity score below {MinScore}", minScore);
                return 0;
            }

            // Perform bulk delete
            var deletedCount = await _context.SemanticClusterItems
                .Where(sci => sci.SimilarityScore < minScore)
                .ExecuteDeleteAsync();

            _logger.LogInformation("Deleted {DeletedCount} cluster items with similarity score below {MinScore}",
                deletedCount, minScore);

            return deletedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting low similarity items with score below {MinScore}", minScore);
            throw;
        }
    }

    public async Task<List<SemanticClusterItem>> SearchByExtractedDataAsync(string fieldName, string fieldValue, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(fieldName))
            {
                throw new ArgumentException("Field name cannot be null or empty", nameof(fieldName));
            }

            if (string.IsNullOrWhiteSpace(fieldValue))
            {
                throw new ArgumentException("Field value cannot be null or empty", nameof(fieldValue));
            }

            _logger.LogDebug("Searching cluster items by extracted data field {FieldName} = {FieldValue}",
                fieldName, fieldValue);

            // Search using JSON query for PostgreSQL or JSON_VALUE for SQL Server
            var items = await _context.SemanticClusterItems
                .AsNoTracking()
                .Include(sci => sci.SemanticCluster)
                .Include(sci => sci.BoatListing)
                .Where(sci => sci.ExtractedData != null &&
                             sci.ExtractedData.Contains($"\"{fieldName}\"") &&
                             sci.ExtractedData.Contains($"\"{fieldValue}\""))
                .OrderByDescending(sci => sci.SimilarityScore)
                .ToListAsync(cancellationToken);

            // Additional filtering for exact matches (since EF Core JSON querying can be limited)
            var filteredItems = items.Where(sci =>
            {
                try
                {
                    if (string.IsNullOrEmpty(sci.ExtractedData)) return false;

                    var extractedData = JsonSerializer.Deserialize<Dictionary<string, object>>(sci.ExtractedData);
                    return extractedData != null &&
                           extractedData.ContainsKey(fieldName) &&
                           extractedData[fieldName]?.ToString()?.Equals(fieldValue, StringComparison.OrdinalIgnoreCase) == true;
                }
                catch (JsonException)
                {
                    return false;
                }
            }).ToList();

            _logger.LogDebug("Found {Count} cluster items matching {FieldName} = {FieldValue}",
                filteredItems.Count, fieldName, fieldValue);

            return filteredItems;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching cluster items by extracted data {FieldName} = {FieldValue}",
                fieldName, fieldValue);
            throw;
        }
    }

    public async Task<Dictionary<int, int>> GetItemCountByClusterAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching item count by cluster");

            var itemCounts = await _context.SemanticClusterItems
                .AsNoTracking()
                .GroupBy(sci => sci.SemanticClusterId)
                .Select(g => new { ClusterId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ClusterId, x => x.Count, cancellationToken);

            _logger.LogDebug("Retrieved item counts for {ClusterCount} clusters", itemCounts.Count);
            return itemCounts;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching item count by cluster");
            throw;
        }
    }

    public async Task<int> DeleteOrphanedItemsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Deleting orphaned cluster items without valid clusters");

            // Find items that reference non-existent clusters
            var orphanedItemsCount = await _context.SemanticClusterItems
                .Where(sci => !_context.SemanticClusters.Any(sc => sc.Id == sci.SemanticClusterId))
                .CountAsync(cancellationToken);

            if (orphanedItemsCount == 0)
            {
                _logger.LogInformation("No orphaned cluster items found");
                return 0;
            }

            // Delete orphaned items
            var deletedCount = await _context.SemanticClusterItems
                .Where(sci => !_context.SemanticClusters.Any(sc => sc.Id == sci.SemanticClusterId))
                .ExecuteDeleteAsync();

            _logger.LogInformation("Deleted {DeletedCount} orphaned cluster items", deletedCount);
            return deletedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting orphaned cluster items");
            throw;
        }
    }

    /// <summary>
    /// Get cluster items with advanced filtering options
    /// </summary>
    public async Task<List<SemanticClusterItem>> GetWithAdvancedFilteringAsync(
        int? clusterId = null,
        decimal? minSimilarity = null,
        decimal? maxSimilarity = null,
        DateTime? createdAfter = null,
        DateTime? createdBefore = null,
        bool includeBoatListing = true,
        bool includeCluster = true,
        string? orderBy = "similarity_desc",
        int? limit = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.SemanticClusterItems.AsNoTracking();

            // Apply filters
            if (clusterId.HasValue)
            {
                query = query.Where(sci => sci.SemanticClusterId == clusterId.Value);
            }

            if (minSimilarity.HasValue)
            {
                query = query.Where(sci => sci.SimilarityScore >= minSimilarity.Value);
            }

            if (maxSimilarity.HasValue)
            {
                query = query.Where(sci => sci.SimilarityScore <= maxSimilarity.Value);
            }

            if (createdAfter.HasValue)
            {
                query = query.Where(sci => sci.CreatedAt >= createdAfter.Value);
            }

            if (createdBefore.HasValue)
            {
                query = query.Where(sci => sci.CreatedAt <= createdBefore.Value);
            }

            // Apply includes
            if (includeCluster)
            {
                query = query.Include(sci => sci.SemanticCluster);
            }

            if (includeBoatListing)
            {
                query = query.Include(sci => sci.BoatListing)
                            .ThenInclude(bl => bl.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1));
            }

            // Apply ordering
            query = orderBy?.ToLower() switch
            {
                "similarity_asc" => query.OrderBy(sci => sci.SimilarityScore),
                "similarity_desc" => query.OrderByDescending(sci => sci.SimilarityScore),
                "created_asc" => query.OrderBy(sci => sci.CreatedAt),
                "created_desc" => query.OrderByDescending(sci => sci.CreatedAt),
                "cluster_id" => query.OrderBy(sci => sci.SemanticClusterId).ThenByDescending(sci => sci.SimilarityScore),
                _ => query.OrderByDescending(sci => sci.SimilarityScore)
            };

            // Apply limit
            if (limit.HasValue)
            {
                query = query.Take(limit.Value);
            }

            var results = await query.ToListAsync(cancellationToken);

            _logger.LogDebug("Advanced filtering returned {Count} cluster items", results.Count);
            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in advanced filtering for cluster items");
            throw;
        }
    }

    /// <summary>
    /// Bulk update similarity scores for cluster items
    /// </summary>
    public async Task<int> BulkUpdateSimilarityScoresAsync(Dictionary<int, decimal> itemScores, CancellationToken cancellationToken = default)
    {
        try
        {
            if (itemScores == null || !itemScores.Any())
            {
                return 0;
            }

            _logger.LogInformation("Bulk updating similarity scores for {Count} items", itemScores.Count);

            var updatedCount = 0;
            var batchSize = 100;
            var batches = itemScores.Keys.Select((item, index) => new { item, index })
                                   .GroupBy(x => x.index / batchSize)
                                   .Select(g => g.Select(x => x.item).ToList())
                                   .ToList();

            foreach (var batch in batches)
            {
                var itemsToUpdate = await _context.SemanticClusterItems
                    .Where(sci => batch.Contains(sci.Id))
                    .ToListAsync(cancellationToken);

                foreach (var item in itemsToUpdate)
                {
                    if (itemScores.ContainsKey(item.Id))
                    {
                        item.SimilarityScore = itemScores[item.Id];
                        // SemanticClusterItem doesn't have UpdatedAt property - using similarity score update
                        updatedCount++;
                    }
                }

                await _context.SaveChangesAsync(cancellationToken);
            }

            _logger.LogInformation("Successfully updated similarity scores for {UpdatedCount} items", updatedCount);
            return updatedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk updating similarity scores");
            throw;
        }
    }

    /// <summary>
    /// Get cluster cohesion metrics
    /// </summary>
    public async Task<Dictionary<int, ClusterCohesionMetrics>> GetClusterCohesionMetricsAsync(List<int>? clusterIds = null, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Calculating cluster cohesion metrics");

            var query = _context.SemanticClusterItems.AsNoTracking();

            if (clusterIds?.Any() == true)
            {
                query = query.Where(sci => clusterIds.Contains(sci.SemanticClusterId));
            }

            var clusterGroups = await query
                .GroupBy(sci => sci.SemanticClusterId)
                .Where(g => g.Count() > 1) // Only clusters with multiple items
                .Select(g => new
                {
                    ClusterId = g.Key,
                    Items = g.ToList()
                })
                .ToListAsync(cancellationToken);

            var cohesionMetrics = new Dictionary<int, ClusterCohesionMetrics>();

            foreach (var cluster in clusterGroups)
            {
                var items = cluster.Items;
                var similarities = items.Select(i => i.SimilarityScore).ToList();

                var metrics = new ClusterCohesionMetrics
                {
                    ClusterId = cluster.ClusterId,
                    ItemCount = items.Count,
                    AverageSimilarity = similarities.Average(),
                    MinSimilarity = similarities.Min(),
                    MaxSimilarity = similarities.Max(),
                    SimilarityRange = similarities.Max() - similarities.Min(),
                    HighCohesionItems = items.Count(i => i.SimilarityScore >= 0.8m),
                    MediumCohesionItems = items.Count(i => i.SimilarityScore >= 0.6m && i.SimilarityScore < 0.8m),
                    LowCohesionItems = items.Count(i => i.SimilarityScore < 0.6m),
                    CohesionScore = CalculateCohesionScore(similarities)
                };

                cohesionMetrics[cluster.ClusterId] = metrics;
            }

            _logger.LogDebug("Calculated cohesion metrics for {ClusterCount} clusters", cohesionMetrics.Count);
            return cohesionMetrics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating cluster cohesion metrics");
            throw;
        }
    }

    // Private helper methods

    private string GetContentTypeFromExtractedData(string? extractedData)
    {
        if (string.IsNullOrEmpty(extractedData))
        {
            return "unknown";
        }

        try
        {
            var data = JsonSerializer.Deserialize<Dictionary<string, object>>(extractedData);

            if (data?.ContainsKey("content_type") == true)
            {
                return data["content_type"]?.ToString()?.ToLower() ?? "unknown";
            }

            if (data?.ContainsKey("type") == true)
            {
                return data["type"]?.ToString()?.ToLower() ?? "unknown";
            }

            // Infer content type from other fields
            if (data?.ContainsKey("boat_type") == true)
            {
                return "boat_listing";
            }

            if (data?.ContainsKey("title") == true || data?.ContainsKey("description") == true)
            {
                return "text_content";
            }

            return "structured_data";
        }
        catch (JsonException)
        {
            return "invalid_json";
        }
    }

    private decimal CalculateCohesionScore(List<decimal> similarities)
    {
        if (!similarities.Any())
        {
            return 0m;
        }

        var average = similarities.Average();
        var variance = similarities.Average(s => (decimal)Math.Pow((double)(s - average), 2));
        var standardDeviation = (decimal)Math.Sqrt((double)variance);

        // Cohesion score: high average similarity with low variance is better
        // Formula: (average_similarity * 0.7) + ((1 - normalized_std_dev) * 0.3)
        var normalizedStdDev = Math.Min(standardDeviation / average, 1m);
        var cohesionScore = (average * 0.7m) + ((1m - normalizedStdDev) * 0.3m);

        return Math.Max(0m, Math.Min(1m, cohesionScore));
    }
}

public class ClusterCohesionMetrics
{
    public int ClusterId { get; set; }
    public int ItemCount { get; set; }
    public decimal AverageSimilarity { get; set; }
    public decimal MinSimilarity { get; set; }
    public decimal MaxSimilarity { get; set; }
    public decimal SimilarityRange { get; set; }
    public int HighCohesionItems { get; set; }
    public int MediumCohesionItems { get; set; }
    public int LowCohesionItems { get; set; }
    public decimal CohesionScore { get; set; }
}
